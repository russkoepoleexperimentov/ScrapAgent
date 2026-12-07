# Screpa Telegram bot

An asynchronous Telegram interface to the Screpa backend. Agent memory, model calls, and tools remain in the backend.

## Setup

Requires Python 3.11+. Create a virtual environment, then install dependencies:

```powershell
py -3.11 -m venv .venv
.venv\Scripts\Activate.ps1
pip install -r requirements.txt
Copy-Item .env.example .env
```

Set `TELEGRAM_BOT_TOKEN`, `API_BASE_URL`, and `ALLOWED_TELEGRAM_IDS` (comma-separated stable numeric Telegram IDs) in `.env`. Leave the allowlist empty only if the bot is intentionally public. SQLite stores credentials, per-user active conversations, and delivered notification IDs under `BOT_DATA_DIR`; protect that directory as you would a credential store.

## Register the Telegram device

The owner issues a registration code through the backend admin interface. In a private server shell, set `REGISTRATION_CODE` in the environment and run:

```powershell
$env:REGISTRATION_CODE = "..."
python -m bot.app register
Remove-Item Env:REGISTRATION_CODE
```

The bot registers with `deviceType: 2`, persists its request ID and polling secret while waiting for approval, then exchanges the secret and stores both tokens. The code is never requested in Telegram. Configure backend device permissions so this device can access the owner's conversations.

## Run

```powershell
python -m bot.app
```

Commands: `/start`, `/new`, `/chats`, `/open <number>`, `/history`, `/notifications`, `/help`, `/logout`, and `/logout-all`. Use the same conversation ID in the CLI to continue shared history.
