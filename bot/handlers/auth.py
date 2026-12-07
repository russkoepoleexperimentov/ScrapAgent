from aiogram import Router
from aiogram.filters import Command
from aiogram.types import Message

from bot.handlers.common import allowed

router = Router()


@router.message(Command("logout"))
async def logout(message: Message, settings, api):
    if not allowed(message, settings): return
    await api.logout()
    await message.answer("Токены этого устройства удалены.")


@router.message(Command("logout-all"))
async def logout_all(message: Message, settings, api):
    if not allowed(message, settings): return
    await api.logout(all_devices=True)
    await message.answer("Сессии всех устройств отозваны. Токены бота удалены.")
