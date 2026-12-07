from aiogram import Router
from aiogram.filters import Command
from aiogram.types import Message

router = Router()


@router.message(Command("help"))
async def help_command(message: Message):
    await message.answer("Команды:\n/start — состояние бота\n/new — новый диалог\n/chats — список диалогов\n/open <номер> — выбрать диалог\n/history — история\n/notifications — проверить уведомления\n/logout — выход этого устройства\n/logout-all — выход всех устройств\n/help — справка")
