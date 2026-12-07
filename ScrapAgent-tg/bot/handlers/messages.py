import asyncio
import json

from aiogram import Router
from aiogram.enums import ParseMode
from aiogram.types import CallbackQuery, InlineKeyboardButton, InlineKeyboardMarkup, Message

from bot.handlers.common import reject_if_unavailable
from bot.presentation.formatter import TELEGRAM_LIMIT, chunks, escape

router = Router()
_locks: dict[str, asyncio.Lock] = {}


@router.callback_query(lambda query: query.data and query.data.startswith("approval:"))
async def decide_action(query: CallbackQuery, settings, api):
    if not query.from_user or (settings.allowed_ids and query.from_user.id not in settings.allowed_ids):
        await query.answer("Нет доступа", show_alert=True)
        return
    _, action_id, decision = query.data.split(":", 2)
    try:
        await api.decide_approval(action_id, decision == "yes")
    except Exception as exc:
        await query.answer(f"Не удалось отправить решение: {str(exc)[:150]}", show_alert=True)
        return
    if query.message:
        await query.message.edit_reply_markup(reply_markup=None)
        await query.message.answer("Действие подтверждено." if decision == "yes" else "Действие отклонено.")
    await query.answer("Решение отправлено")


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
                elif kind.endswith("approval.required"):
                    action_id = str(event.get("actionId", ""))
                    if not action_id or len(action_id) > 40:
                        raise RuntimeError("Backend вернул некорректный actionId для подтверждения")
                    description = escape(str(event.get("description") or event.get("toolName") or "Действие требует подтверждения"))
                    arguments = event.get("arguments")
                    if isinstance(arguments, str):
                        details = arguments
                    elif arguments is not None:
                        details = json.dumps(arguments, ensure_ascii=False, indent=2)
                    else:
                        details = ""
                    expires = escape(str(event.get("expiresAt", "")))
                    prompt = f"<b>Нужно подтверждение</b>\n{description}"
                    if details:
                        prompt += f"\n<pre>{escape(details[:2500])}</pre>"
                    if expires:
                        prompt += f"\nИстекает: {expires}"
                    keyboard = InlineKeyboardMarkup(inline_keyboard=[[InlineKeyboardButton(text="Подтвердить", callback_data=f"approval:{action_id}:yes"), InlineKeyboardButton(text="Отклонить", callback_data=f"approval:{action_id}:no")]])
                    await message.answer(prompt[:TELEGRAM_LIMIT], parse_mode=ParseMode.HTML, reply_markup=keyboard)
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
