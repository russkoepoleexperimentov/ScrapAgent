from aiogram import Router
from aiogram.filters import Command
from aiogram.types import Message

from bot.handlers.common import reject_if_unavailable

router = Router()


@router.message(Command("start"))
async def start(message: Message, settings, api, repository):
    if await reject_if_unavailable(message, settings, api):
        return
    current = repository.active_conversation(message.from_user.id)
    await message.answer("Бот подключён к backend. Обычный текст отправляется в активный диалог.\n"
                         f"Активный диалог: <code>{current or 'не выбран — используйте /new'}</code>\n/help",
                         parse_mode="HTML")
