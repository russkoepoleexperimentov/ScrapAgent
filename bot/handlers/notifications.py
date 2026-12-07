import asyncio

from aiogram import Router
from aiogram.filters import Command
from aiogram.types import Message

from bot.handlers.common import reject_if_unavailable
from bot.presentation.formatter import escape

router = Router()


async def deliver(bot, api, repository, settings, chat_id: int) -> int:
    items = await api.get_json("/api/v1/notifications")
    count = 0
    for item in items:
        notification_id = str(item["id"])
        if repository.notification_seen(notification_id):
            # Delivery may have succeeded just before an ack failure or process crash.
            await api._request("POST", f"/api/v1/notifications/{notification_id}/ack")
            continue
        text = escape(str(item.get("text", "")))
        due = escape(str(item.get("dueAt", "")))
        queued = escape(str(item.get("queuedAt", "")))
        await bot.send_message(chat_id, f"🔔 {text}\n<i>Срок: {due or '—'} · В очереди: {queued or '—'}</i>", parse_mode="HTML")
        repository.mark_notification(notification_id)
        await api._request("POST", f"/api/v1/notifications/{notification_id}/ack")
        count += 1
    return count


@router.message(Command("notifications"))
async def check_notifications(message: Message, settings, api, repository, bot):
    if await reject_if_unavailable(message, settings, api): return
    count = await deliver(bot, api, repository, settings, message.chat.id)
    if count == 0:
        await message.answer("Новых уведомлений нет.")


async def notification_loop(bot, api, repository, settings):
    while True:
        await asyncio.sleep(settings.poll_interval_seconds)
        if not api.authorized():
            continue
        for telegram_id in settings.allowed_ids:
            try:
                await deliver(bot, api, repository, settings, telegram_id)
            except Exception:
                # Retry on the next poll; IDs are persisted only after Telegram delivery.
                continue
