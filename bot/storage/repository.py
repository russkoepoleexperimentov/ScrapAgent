import sqlite3
import os
from pathlib import Path
from typing import Any


class Repository:
    """Small local store for device credentials and Telegram-specific state."""

    def __init__(self, path: Path):
        path.parent.mkdir(parents=True, exist_ok=True)
        try:
            os.chmod(path.parent, 0o700)
        except OSError:
            pass
        self.db = sqlite3.connect(path)
        try:
            os.chmod(path, 0o600)
        except OSError:
            pass
        self.db.row_factory = sqlite3.Row
        self.db.executescript("""
            CREATE TABLE IF NOT EXISTS settings (key TEXT PRIMARY KEY, value TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS user_state (telegram_id INTEGER PRIMARY KEY, conversation_id TEXT);
            CREATE TABLE IF NOT EXISTS delivered_notifications (notification_id TEXT PRIMARY KEY);
        """)
        self.db.commit()

    def get(self, key: str) -> str | None:
        row = self.db.execute("SELECT value FROM settings WHERE key=?", (key,)).fetchone()
        return row["value"] if row else None

    def set(self, key: str, value: str) -> None:
        self.db.execute("INSERT INTO settings VALUES (?, ?) ON CONFLICT(key) DO UPDATE SET value=excluded.value", (key, value))
        self.db.commit()

    def delete_many(self, *keys: str) -> None:
        self.db.executemany("DELETE FROM settings WHERE key=?", [(key,) for key in keys])
        self.db.commit()

    def get_json(self, key: str) -> dict[str, Any] | None:
        import json
        value = self.get(key)
        return json.loads(value) if value else None

    def set_json(self, key: str, value: dict[str, Any]) -> None:
        import json
        self.set(key, json.dumps(value))

    def active_conversation(self, telegram_id: int) -> str | None:
        row = self.db.execute("SELECT conversation_id FROM user_state WHERE telegram_id=?", (telegram_id,)).fetchone()
        return row["conversation_id"] if row else None

    def set_active_conversation(self, telegram_id: int, conversation_id: str) -> None:
        self.db.execute("INSERT INTO user_state VALUES (?, ?) ON CONFLICT(telegram_id) DO UPDATE SET conversation_id=excluded.conversation_id", (telegram_id, conversation_id))
        self.db.commit()

    def notification_seen(self, notification_id: str) -> bool:
        return self.db.execute("SELECT 1 FROM delivered_notifications WHERE notification_id=?", (notification_id,)).fetchone() is not None

    def mark_notification(self, notification_id: str) -> None:
        self.db.execute("INSERT OR IGNORE INTO delivered_notifications VALUES (?)", (notification_id,))
        self.db.commit()

    def close(self) -> None:
        self.db.close()
