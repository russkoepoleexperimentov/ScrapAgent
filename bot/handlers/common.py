from aiogram.types import Message

from bot.api.client import BackendClient
from bot.config import Settings
from bot.storage.repository import Repository


def allowed(message: Message, settings: Settings) -> bool:
    return bool(message.from_user and (not settings.allowed_ids or message.from_user.id in settings.allowed_ids))


async def reject_if_unavailable(message: Message, settings: Settings, api: BackendClient) -> bool:
    if not allowed(message, settings):
        await message.answer("У вас нет доступа к этому боту.")
        return True
    if not api.authorized():
        await message.answer("Устройство не зарегистрировано. Владелец должен запустить команду регистрации на сервере.")
        return True
    return False


def context(settings: Settings, api: BackendClient, repository: Repository) -> dict:
    return {"settings": settings, "api": api, "repository": repository}
