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

Use **Start and Open** to access the browser panel. The launcher retrieves the
official local URL from `claude-science url` and opens it automatically. Do not
bookmark a bare `http://localhost:8000` address: Claude Science requires the
locally generated URL for browser access.

Saving a BYOK configuration does not restart the proxy or Claude Science.
The API key, endpoint, and model mapping are reloaded by the proxy before the
next request. Changes to the proxy listening host or port still require a
manual restart.

## Troubleshooting

- **Browser says that you have been signed out:** return to the launcher and
  choose **Start and Open**. It opens a fresh local Claude Science URL.
- **The launcher shows an incorrect stopped status after startup:** this has
  been fixed in v1.0.1. The launcher now checks the proxy and Claude Science
  directly inside WSL.
- **A saved endpoint or model does not take effect:** this has been fixed in
  v1.0.2. Save the configuration and send the next request; no restart is
  required.
- **Configuration does not save on the first attempt:** start WSL once, then
  save again. The launcher retries the safe local write after a cold WSL start.

## Notes

This project stores API configuration locally and masks secrets in logs. Do not
commit `byok-proxy.json`, `.env`, logs, or compiled EXE files.
