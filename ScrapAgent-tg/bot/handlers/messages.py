import asyncio

from aiogram import Router
from aiogram.enums import ParseMode
from aiogram.types import Message

from bot.handlers.common import reject_if_unavailable
from bot.presentation.formatter import TELEGRAM_LIMIT, chunks, escape

router = Router()
_locks: dict[str, asyncio.Lock] = {}


@router.message()
async def send_text(message: Message, settings, api, repository):
    if not message.text or message.text.startswith("/"):
        return
    if await reject_if_unavailable(message, settings, api): return
    conversation_id = repository.active_conversation(message.from_user.id)
    if not conversation_id:
        await message.answer("Сначала выберите диалог через /chats и /open или создайте его командой /new.")
        return
    lock = _locks.setdefault(conversation_id, asyncio.Lock())
    async with lock:
        status = await message.answer("Думаю…")
        answer = ""
        tool_status = ""
        completed = False
        rendered = "Думаю…"
        last_update = 0.0
        try:
            async for event in api.stream_message(conversation_id, message.text):
                kind = event.get("type", event.get("event", ""))
                if kind.endswith("message.delta"):
                    answer += str(event.get("text", event.get("delta", event.get("content", ""))))
                elif kind.endswith("tool.started"):
                    name = escape(str(event.get("name", event.get("tool", "инструмент"))))
                    tool_status = f"⏳ Выполняю: {name}"
                elif kind.endswith("error"):
                    err = event.get("error", event)
                    code = escape(str(err.get("code", "error"))) if isinstance(err, dict) else "error"
                    detail = escape(str(err.get("message", err))) if isinstance(err, dict) else escape(str(err))
                    content = (f"<b>Ошибка {code}:</b> {detail}\n\n{escape(answer)}" if answer else f"<b>Ошибка {code}:</b> {detail}")
                    content = content[:TELEGRAM_LIMIT]
                    if content != rendered:
                        await status.edit_text(content, parse_mode=ParseMode.HTML)
                    return
                elif kind.endswith("turn.completed"):
                    usage = event.get("usage")
                    if usage:
                        repository.set_json(f"usage:{message.from_user.id}", usage)
                    completed = True
                    break
                elif kind.endswith("usage"):
                    repository.set_json(f"usage:{message.from_user.id}", event)
                now = asyncio.get_running_loop().time()
                if answer and now - last_update >= 1.2:
                    content = escape(answer[:TELEGRAM_LIMIT])
                    if content != rendered:
                        await status.edit_text(content, parse_mode=ParseMode.HTML)
                        rendered = content
                    last_update = now
                elif tool_status and now - last_update >= 1.2:
                    content = tool_status[:TELEGRAM_LIMIT]
                    if content != rendered:
                        await status.edit_text(content, parse_mode=ParseMode.HTML)
                        rendered = content
                    last_update = now
            if answer:
                pieces = chunks(answer, TELEGRAM_LIMIT - 100)
                ending = "" if completed else "\n\nОтвет мог быть неполным: поток завершился без turn.completed."
                content = escape(pieces[0]) + escape(ending)
                if content != rendered:
                    await status.edit_text(content, parse_mode=ParseMode.HTML)
                for piece in pieces[1:]:
                    await message.answer(escape(piece), parse_mode=ParseMode.HTML)
            elif status.text == "Думаю…":
                await status.edit_text("Ход завершён без текстового ответа.")
        except Exception as exc:
            partial = f"\n\nЧастичный ответ:\n{escape(answer[:2500])}" if answer else ""
            error_text = f"Поток ответа оборвался; ответ мог быть неполным. {escape(str(exc))[:500]}{partial}"
            try:
                if error_text != rendered:
                    await status.edit_text(error_text[:TELEGRAM_LIMIT], parse_mode=ParseMode.HTML)
            except Exception:
                # Telegram edit failures must not be reported as backend stream failures.
                pass
