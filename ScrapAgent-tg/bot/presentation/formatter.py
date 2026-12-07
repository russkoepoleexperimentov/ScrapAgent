import html
from typing import Any

from aiogram.enums import ParseMode


TELEGRAM_LIMIT = 4096


def escape(value: str) -> str:
    return html.escape(value, quote=False)


def chunks(text: str, limit: int = TELEGRAM_LIMIT) -> list[str]:
    if not text:
        return [" "]
    return [text[i:i + limit] for i in range(0, len(text), limit)]


def history_text(messages: list[dict[str, Any]]) -> str:
    lines = []
    for item in messages:
        role = item.get("role", "unknown")
        text = item.get("text", "")
        if role in ("user", "assistant"):
            lines.append(f"<b>{escape(role.title())}:</b> {escape(str(text))}")
    return "\n\n".join(lines) or "История пуста."


HTML_MODE = ParseMode.HTML
