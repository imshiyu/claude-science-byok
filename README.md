# Claude Science BYOK Launcher

Powered by Shiyu.

This repository is a small Windows + WSL launcher for running Claude Science
with a personal API key and an OpenAI-compatible endpoint.

## What Is Included

- `ClaudeScienceBYOK-Control.cs` - Windows Forms launcher source.
- `ClaudeScienceBYOK.ico` - application icon.
- `proxy.py` - local Anthropic-to-OpenAI-compatible proxy.
- `setup_token.py` - local Claude Science token bootstrap helper.
- `start-wsl.sh` - WSL startup script for the proxy and Claude Science daemon.
- `build-windows.ps1` / `build-windows.cmd` - Windows build helpers.
- `config.example.json` - example BYOK configuration.

The compiled application is published in GitHub Releases, not committed to the
source tree.

## Local Layout

The launcher resolves paths at runtime from the directory where the EXE is
placed. No user-specific Windows path is required in the source code.

The BYOK configuration uses Claude Science's local data directory:

```text
~/.claude-science/byok-proxy.json
```

## Configuration

Copy `config.example.json` to `~/.claude-science/byok-proxy.json` in WSL, or
edit it through the launcher UI.

```json
{
  "api_key": "sk-xxx",
  "base_url": "https://api.openai.com",
  "listen_host": "127.0.0.1",
  "listen_port": 8787,
  "model_map": {
    "claude-opus-4-8": "gpt-5.5",
    "claude-sonnet-5": "gpt-5.5",
    "claude-fable-5": "gpt-5.5"
  },
  "default_model": "gpt-5.5"
}
```

`base_url` should be the OpenAI-compatible service root, without
`/v1/chat/completions`.

## Build

From Windows PowerShell:

```powershell
.\build-windows.ps1
```

The output is:

```text
ClaudeScienceBYOK.exe
```

## Run

Open the EXE or use the desktop shortcut. The launcher can:

- start Claude Science through WSL,
- stop Claude Science and the BYOK proxy,
- edit API key, endpoint, and model,
- add or remove local folder access entries for Claude Science,
- show service/proxy/upstream status,
- switch between dark and light UI,
- open the browser panel.

## Notes

This project stores API configuration locally and masks secrets in logs. Do not
commit `byok-proxy.json`, `.env`, logs, or compiled EXE files.
