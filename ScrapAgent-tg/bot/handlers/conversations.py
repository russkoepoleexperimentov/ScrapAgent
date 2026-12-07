import uuid

from aiogram import Router
from aiogram.filters import Command
from aiogram.types import Message

from bot.handlers.common import reject_if_unavailable
from bot.presentation.formatter import escape

router = Router()


@router.message(Command("new"))
async def new_chat(message: Message, settings, api, repository):
    if await reject_if_unavailable(message, settings, api): return
    conversation_id = str(uuid.uuid4())
    repository.set_active_conversation(message.from_user.id, conversation_id)
    await message.answer(f"Новый диалог: <code>{conversation_id}</code>", parse_mode="HTML")


@router.message(Command("chats"))
async def chats(message: Message, settings, api, repository):
    if await reject_if_unavailable(message, settings, api): return
    items = await api.get_json("/api/v1/conversations")
    repository.set_json(f"chats:{message.from_user.id}", {"items": items})
    if not items:
        await message.answer("Диалогов пока нет. Создайте новый командой /new.")
        return
    lines = [f"{i}. <code>{escape(str(item.get('conversationId', '')))}</code> — {escape(str(item.get('preview') or ''))[:180]}" for i, item in enumerate(items, 1)]
    await message.answer("\n".join(lines)[:4096] + "\nВыберите командой /open номер.", parse_mode="HTML")


@router.message(Command("open"))
async def open_chat(message: Message, settings, api, repository):
    if await reject_if_unavailable(message, settings, api): return
    parts = (message.text or "").split(maxsplit=1)
    chats = repository.get_json(f"chats:{message.from_user.id}")
    if len(parts) != 2 or not parts[1].isdigit() or not chats:
        await message.answer("Сначала выполните /chats, затем /open номер.")
        return
    index = int(parts[1]) - 1
    if not 0 <= index < len(chats["items"]):
        await message.answer("Нет такого номера в последнем списке диалогов.")
        return
    conversation_id = chats["items"][index]["conversationId"]
    repository.set_active_conversation(message.from_user.id, conversation_id)
    await message.answer(f"Активный диалог: <code>{escape(conversation_id)}</code>", parse_mode="HTML")


@router.message(Command("history"))
async def history(message: Message, settings, api, repository):
    if await reject_if_unavailable(message, settings, api): return
    conversation_id = repository.active_conversation(message.from_user.id)
    if not conversation_id:
        await message.answer("Выберите диалог через /chats и /open или создайте через /new.")
        return
    from bot.presentation.formatter import chunks, history_text
    data = await api.get_json(f"/api/v1/conversations/{conversation_id}")
    messages = data.get("messages", []) if isinstance(data, dict) else data
    rendered = history_text(messages)
    for part in chunks(rendered):
        await message.answer(part, parse_mode="HTML")
