#!/usr/bin/env python3
"""Local Anthropic-compatible facade for OpenAI-compatible chat endpoints."""

import json
import os
import sys
import threading
import time
import uuid
import urllib.error
import urllib.request
from http.server import BaseHTTPRequestHandler, HTTPServer
from pathlib import Path
from socketserver import ThreadingMixIn
from typing import Any


DATA_DIR = Path(os.environ.get("CLAUDE_SCIENCE_DATA_DIR", Path.home() / ".claude-science"))
CONFIG_PATH = Path(os.environ.get("BYOK_CONFIG", DATA_DIR / "byok-proxy.json"))


def load_config():
    cfg = {
        "api_key": os.environ.get("BYOK_API_KEY", ""),
        "base_url": os.environ.get("BYOK_BASE_URL", "https://api.openai.com"),
        "listen_host": "127.0.0.1",
        "listen_port": 8787,
        "model_map": {},
        "default_model": os.environ.get("BYOK_MODEL", "gpt-5.5"),
    }
    if CONFIG_PATH.exists():
        cfg.update(json.loads(CONFIG_PATH.read_text(encoding="utf-8")))
    if os.environ.get("BYOK_API_KEY"):
        cfg["api_key"] = os.environ["BYOK_API_KEY"]
    if os.environ.get("BYOK_BASE_URL"):
        cfg["base_url"] = os.environ["BYOK_BASE_URL"]
    if os.environ.get("BYOK_MODEL"):
        cfg["default_model"] = os.environ["BYOK_MODEL"]
    return cfg


CFG = load_config()
CFG_LOCK = threading.Lock()


def config_stamp():
    try:
        return CONFIG_PATH.stat().st_mtime_ns
    except OSError:
        return None


CFG_STAMP = config_stamp()


def current_config():
    """Reload request configuration after a successful atomic config save."""
    global CFG, CFG_STAMP
    stamp = config_stamp()
    if stamp == CFG_STAMP:
        return CFG
    with CFG_LOCK:
        stamp = config_stamp()
        if stamp == CFG_STAMP:
            return CFG
        try:
            updated = load_config()
        except (OSError, ValueError, json.JSONDecodeError):
            return CFG
        CFG = updated
        CFG_STAMP = stamp
        return CFG


def map_model(name, cfg=None):
    cfg = cfg or current_config()
    if not name:
        return str(cfg.get("default_model") or "gpt-5.5")
    model_map = cfg.get("model_map") or {}
    return str(model_map.get(name) or cfg.get("default_model") or name)


def content_text(content: Any) -> str:
    if content is None:
        return ""
    if isinstance(content, str):
        return content
    if isinstance(content, list):
        parts = []
        for block in content:
            if isinstance(block, str):
                parts.append(block)
            elif isinstance(block, dict):
                btype = block.get("type")
                if btype == "text":
                    parts.append(str(block.get("text", "")))
                elif btype == "tool_result":
                    parts.append(content_text(block.get("content")))
        return "\n".join(p for p in parts if p)
    return str(content)


def openai_content(content: Any) -> Any:
    if isinstance(content, str):
        return content
    if not isinstance(content, list):
        return content_text(content)
    out = []
    for block in content:
        if isinstance(block, str):
            out.append({"type": "text", "text": block})
            continue
        if not isinstance(block, dict):
            out.append({"type": "text", "text": str(block)})
            continue
        if block.get("type") == "text":
            out.append({"type": "text", "text": str(block.get("text", ""))})
        elif block.get("type") == "image":
            source = block.get("source") or {}
            media = source.get("media_type", "image/png")
            data = source.get("data", "")
            if source.get("type") == "base64" and data:
                out.append({"type": "image_url", "image_url": {"url": f"data:{media};base64,{data}"}})
    return out or content_text(content)


def convert_tools(tools):
    if not isinstance(tools, list):
        return []
    converted = []
    for tool in tools:
        if not isinstance(tool, dict) or not tool.get("name"):
            continue
        converted.append(
            {
                "type": "function",
                "function": {
                    "name": tool["name"],
                    "description": tool.get("description", ""),
                    "parameters": tool.get("input_schema") or {"type": "object", "properties": {}},
                },
            }
        )
    return converted


def convert_messages(req):
    messages = []
    system = req.get("system")
    if system:
        messages.append({"role": "system", "content": content_text(system)})

    for msg in req.get("messages", []):
        role = msg.get("role")
        content = msg.get("content")
        if role == "assistant" and isinstance(content, list):
            text_parts = []
            tool_calls = []
            for block in content:
                if not isinstance(block, dict):
                    text_parts.append(str(block))
                    continue
                if block.get("type") == "text":
                    text_parts.append(str(block.get("text", "")))
                elif block.get("type") == "tool_use":
                    tool_calls.append(
                        {
                            "id": block.get("id") or f"call_{uuid.uuid4().hex}",
                            "type": "function",
                            "function": {
                                "name": block.get("name", ""),
                                "arguments": json.dumps(block.get("input") or {}, ensure_ascii=False),
                            },
                        }
                    )
            item = {"role": "assistant", "content": "\n".join(t for t in text_parts if t) or None}
            if tool_calls:
                item["tool_calls"] = tool_calls
            messages.append(item)
        elif role == "user" and isinstance(content, list) and any(
            isinstance(b, dict) and b.get("type") == "tool_result" for b in content
        ):
            normal = [b for b in content if not (isinstance(b, dict) and b.get("type") == "tool_result")]
            if normal:
                messages.append({"role": "user", "content": openai_content(normal)})
            for block in content:
                if isinstance(block, dict) and block.get("type") == "tool_result":
                    messages.append(
                        {
                            "role": "tool",
                            "tool_call_id": block.get("tool_use_id", ""),
                            "content": content_text(block.get("content")),
                        }
                    )
        else:
            messages.append({"role": role or "user", "content": openai_content(content)})
    return messages


def to_openai_request(req, model):
    out = {
        "model": model,
        "messages": convert_messages(req),
        "stream": bool(req.get("stream")),
    }
    for src, dst in [
        ("max_tokens", "max_tokens"),
        ("temperature", "temperature"),
        ("top_p", "top_p"),
        ("stop_sequences", "stop"),
    ]:
        if src in req and req[src] is not None:
            out[dst] = req[src]
    tools = convert_tools(req.get("tools"))
    if tools:
        out["tools"] = tools
        choice = req.get("tool_choice")
        if isinstance(choice, dict) and choice.get("type") == "tool":
            out["tool_choice"] = {"type": "function", "function": {"name": choice.get("name", "")}}
        elif isinstance(choice, dict) and choice.get("type") in {"auto", "any"}:
            out["tool_choice"] = "auto"
    return out


def to_anthropic_response(data, model):
    choice = (data.get("choices") or [{}])[0]
    msg = choice.get("message") or {}
    content = []
    if msg.get("content"):
        content.append({"type": "text", "text": msg["content"]})
    for call in msg.get("tool_calls") or []:
        fn = call.get("function") or {}
        args = fn.get("arguments") or "{}"
        try:
            parsed = json.loads(args)
        except Exception:
            parsed = {"raw": args}
        content.append(
            {
                "type": "tool_use",
                "id": call.get("id") or f"call_{uuid.uuid4().hex}",
                "name": fn.get("name", ""),
                "input": parsed,
            }
        )
    usage = data.get("usage") or {}
    finish = choice.get("finish_reason")
    return {
        "id": data.get("id") or f"msg_{uuid.uuid4().hex}",
        "type": "message",
        "role": "assistant",
        "model": model,
        "content": content or [{"type": "text", "text": ""}],
        "stop_reason": "tool_use" if any(b["type"] == "tool_use" for b in content) else ("max_tokens" if finish == "length" else "end_turn"),
        "stop_sequence": None,
        "usage": {
            "input_tokens": int(usage.get("prompt_tokens") or 0),
            "output_tokens": int(usage.get("completion_tokens") or 0),
        },
    }


def sse(event, data):
    return f"event: {event}\ndata: {json.dumps(data, ensure_ascii=False)}\n\n".encode("utf-8")


class Handler(BaseHTTPRequestHandler):
    server_version = "ClaudeScienceBYOK/1.0"

    def log_message(self, fmt, *args):
        sys.stderr.write("[%s] %s\n" % (time.strftime("%H:%M:%S"), fmt % args))

    def read_json(self):
        length = int(self.headers.get("Content-Length", "0"))
        body = self.rfile.read(length)
        return json.loads(body.decode("utf-8"))

    def send_json(self, code, data):
        body = json.dumps(data, ensure_ascii=False).encode("utf-8")
        self.send_response(code)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        if self.path != "/health":
            self.send_json(404, {"error": "not found"})
            return
        cfg = current_config()
        key = str(cfg.get("api_key") or "")
        self.send_json(
            200,
            {
                "status": "ok",
                "upstream": cfg.get("base_url"),
                "key_prefix": key[:8] + "..." if key else "",
                "model_map": cfg.get("model_map") or {},
                "default_model": cfg.get("default_model"),
            },
        )

    def do_OPTIONS(self):
        self.send_response(204)
        self.send_header("Access-Control-Allow-Origin", "*")
        self.send_header("Access-Control-Allow-Headers", "authorization,content-type,anthropic-version")
        self.send_header("Access-Control-Allow-Methods", "GET,POST,OPTIONS")
        self.end_headers()

    def do_POST(self):
        if not self.path.startswith("/v1/messages"):
            self.send_json(404, {"error": "only /v1/messages is supported"})
            return
        try:
            req = self.read_json()
            model = map_model(req.get("model"), current_config())
            upstream = to_openai_request(req, model)
            if upstream.get("stream"):
                self.forward_stream(upstream, model)
            else:
                self.forward_json(upstream, model)
        except Exception as exc:
            self.send_json(500, {"type": "error", "error": {"type": "proxy_error", "message": str(exc)}})

    def make_request(self, payload):
        cfg = current_config()
        url = str(cfg.get("base_url", "")).rstrip("/") + "/v1/chat/completions"
        api_key = str(cfg.get("api_key") or "")
        return urllib.request.Request(
            url,
            data=json.dumps(payload, ensure_ascii=False).encode("utf-8"),
            headers={
                "Content-Type": "application/json",
                "Authorization": f"Bearer {api_key}",
            },
            method="POST",
        )

    def forward_json(self, payload, model):
        try:
            with urllib.request.urlopen(self.make_request(payload), timeout=180) as resp:
                data = json.loads(resp.read().decode("utf-8"))
        except urllib.error.HTTPError as exc:
            body = exc.read().decode("utf-8", errors="replace")
            self.send_json(exc.code, {"type": "error", "error": {"type": "upstream_error", "message": body}})
            return
        self.send_json(200, to_anthropic_response(data, model))

    def forward_stream(self, payload, model):
        self.send_response(200)
        self.send_header("Content-Type", "text/event-stream; charset=utf-8")
        self.send_header("Cache-Control", "no-cache")
        self.end_headers()

        message_id = f"msg_{uuid.uuid4().hex}"
        self.wfile.write(
            sse(
                "message_start",
                {
                    "type": "message_start",
                    "message": {
                        "id": message_id,
                        "type": "message",
                        "role": "assistant",
                        "model": model,
                        "content": [],
                        "stop_reason": None,
                        "stop_sequence": None,
                        "usage": {"input_tokens": 0, "output_tokens": 0},
                    },
                },
            )
        )

        text_open = False
        block_index = 0
        tool_blocks = {}
        saw_tool = False
        finish_reason = None

        def close_text():
            nonlocal text_open, block_index
            if text_open:
                self.wfile.write(sse("content_block_stop", {"type": "content_block_stop", "index": block_index}))
                text_open = False
                block_index += 1

        def start_tool(idx):
            nonlocal saw_tool
            state = tool_blocks.setdefault(idx, {"id": None, "name": None, "args": "", "sent": 0, "started": False, "block_index": None})
            if state["started"] or not state["name"]:
                return state
            close_text()
            state["id"] = state["id"] or f"call_{uuid.uuid4().hex}"
            state["block_index"] = len([s for s in tool_blocks.values() if s.get("started")]) + block_index
            self.wfile.write(
                sse(
                    "content_block_start",
                    {
                        "type": "content_block_start",
                        "index": state["block_index"],
                        "content_block": {
                            "type": "tool_use",
                            "id": state["id"],
                            "name": state["name"],
                            "input": {},
                        },
                    },
                )
            )
            state["started"] = True
            saw_tool = True
            return state

        def close_tools():
            nonlocal block_index
            opened = sorted(
                [s for s in tool_blocks.values() if s.get("started")],
                key=lambda s: int(s.get("block_index") or 0),
            )
            for state in opened:
                self.wfile.write(sse("content_block_stop", {"type": "content_block_stop", "index": state["block_index"]}))
            if opened:
                block_index = max(int(s.get("block_index") or 0) for s in opened) + 1

        try:
            with urllib.request.urlopen(self.make_request(payload), timeout=180) as resp:
                for raw in resp:
                    line = raw.decode("utf-8", errors="replace").strip()
                    if not line.startswith("data:"):
                        continue
                    body = line[5:].strip()
                    if body == "[DONE]":
                        break
                    chunk = json.loads(body)
                    choice = (chunk.get("choices") or [{}])[0]
                    delta = choice.get("delta") or {}
                    finish_reason = choice.get("finish_reason") or finish_reason
                    text = delta.get("content")
                    if text:
                        if not text_open:
                            self.wfile.write(
                                sse("content_block_start", {"type": "content_block_start", "index": block_index, "content_block": {"type": "text", "text": ""}})
                            )
                            text_open = True
                        self.wfile.write(sse("content_block_delta", {"type": "content_block_delta", "index": block_index, "delta": {"type": "text_delta", "text": text}}))
                        self.wfile.flush()
                    for call in delta.get("tool_calls") or []:
                        idx = int(call.get("index") or 0)
                        state = tool_blocks.setdefault(idx, {"id": None, "name": None, "args": "", "sent": 0, "started": False, "block_index": None})
                        if call.get("id"):
                            state["id"] = call.get("id")
                        fn = call.get("function") or {}
                        if fn.get("name"):
                            state["name"] = fn.get("name")
                        arg_delta = fn.get("arguments") or ""
                        if arg_delta:
                            state["args"] += arg_delta
                        state = start_tool(idx)
                        if state.get("started"):
                            pending = state["args"][int(state.get("sent") or 0) :]
                            if pending:
                                self.wfile.write(
                                    sse(
                                        "content_block_delta",
                                        {
                                            "type": "content_block_delta",
                                            "index": state["block_index"],
                                            "delta": {"type": "input_json_delta", "partial_json": pending},
                                        },
                                    )
                                )
                                state["sent"] = len(state["args"])
                                self.wfile.flush()
        except Exception as exc:
            self.wfile.write(sse("error", {"type": "error", "error": {"type": "upstream_error", "message": str(exc)}}))
        finally:
            close_text()
            close_tools()
            if saw_tool or finish_reason == "tool_calls":
                stop_reason = "tool_use"
            elif finish_reason == "length":
                stop_reason = "max_tokens"
            else:
                stop_reason = "end_turn"
            self.wfile.write(
                sse(
                    "message_delta",
                    {"type": "message_delta", "delta": {"stop_reason": stop_reason, "stop_sequence": None}, "usage": {"output_tokens": 0}},
                )
            )
            self.wfile.write(sse("message_stop", {"type": "message_stop"}))
            self.wfile.flush()


class ThreadingServer(ThreadingMixIn, HTTPServer):
    daemon_threads = True


def main():
    cfg = current_config()
    if not cfg.get("api_key") or cfg.get("api_key") == "sk-xxx":
        sys.exit(f"Set api_key in {CONFIG_PATH}")
    host = str(cfg.get("listen_host") or "127.0.0.1")
    port = int(cfg.get("listen_port") or 8787)
    print(f"BYOK proxy listening on http://{host}:{port}", flush=True)
    ThreadingServer((host, port), Handler).serve_forever()


if __name__ == "__main__":
    main()
