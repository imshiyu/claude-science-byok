#!/usr/bin/env python3
"""Create a local Claude Science OAuth cache entry for BYOK mode."""

import json
import os
import re
import sys
from pathlib import Path

try:
    from cryptography.fernet import Fernet
except ImportError:
    sys.exit("Missing dependency: pip install cryptography")


ACCOUNT_ID = "byok-user-000000000000000000"
DATA_DIR = Path(os.environ.get("CLAUDE_SCIENCE_DATA_DIR", Path.home() / ".claude-science"))
KEY_FILE = DATA_DIR / "encryption.key"
TOKEN_DIR = DATA_DIR / ".oauth-tokens"


def read_fernet_key():
    if not KEY_FILE.exists():
        sys.exit("Claude Science encryption.key not found. Start Claude Science once first.")
    for line in KEY_FILE.read_text(encoding="utf-8", errors="ignore").splitlines():
        if line.startswith("OAUTH_ENCRYPTION_KEY="):
            key = line.split("=", 1)[1].strip()
            return key + ("=" * ((4 - len(key) % 4) % 4))
    sys.exit("OAUTH_ENCRYPTION_KEY was not found in encryption.key")


def main():
    token = {
        "access_token": "local-byok-proxy-token",
        "refresh_token": "local-byok-refresh-token",
        "api_key": None,
        "token_expires_at": "2099-12-31T23:59:59Z",
        "provider": "anthropic",
        "scopes": "openid profile email",
        "email": "byok@localhost",
        "account_uuid": ACCOUNT_ID,
        "subscription_type": "max",
        "rate_limit_tier": "tier_5",
        "seat_tier": "enterprise_usage_based",
        "org_uuid": None,
        "billing_type": "api",
        "has_extra_usage_enabled": True,
    }

    fernet = Fernet(read_fernet_key().encode("utf-8"))
    encrypted = fernet.encrypt(json.dumps(token, separators=(",", ":")).encode("utf-8"))

    TOKEN_DIR.mkdir(mode=0o700, parents=True, exist_ok=True)
    safe_name = re.sub(r"[^A-Za-z0-9_-]", "", ACCOUNT_ID)
    target = TOKEN_DIR / f"{safe_name}.enc"
    target.write_bytes(encrypted)
    target.chmod(0o600)

    print(f"Token cache written: {target}")
    print(f"Account: {ACCOUNT_ID}")


if __name__ == "__main__":
    main()
