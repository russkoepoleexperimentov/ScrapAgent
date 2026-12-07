import asyncio
import sys

from aiogram import Bot, Dispatcher
from aiogram.client.default import DefaultBotProperties
from aiogram.enums import ParseMode

from bot.api.client import BackendClient
from bot.config import Settings
from bot.handlers import auth, conversations, help as help_handler, messages, notifications, start
from bot.storage.repository import Repository


async def main() -> None:
    settings = Settings()
    if len(sys.argv) > 1 and sys.argv[1] == "register":
        import os
        code = os.environ.get("REGISTRATION_CODE")
        if not code:
            raise SystemExit("Set REGISTRATION_CODE in the environment; never send it in Telegram.")
        repository = Repository(settings.database_path)
        api = BackendClient(settings.api_base_url, repository)
        try:
            await api.register(code, settings.device_name, settings.client_identifier, settings.poll_interval_seconds)
            print("Telegram device registered; tokens stored in local SQLite database.")
        finally:
            await api.close()
            repository.close()
        return
    if not settings.telegram_bot_token:
        raise SystemExit("Set TELEGRAM_BOT_TOKEN in .env")
    settings.bot_data_dir.mkdir(parents=True, exist_ok=True)
    repository = Repository(settings.database_path)
    api = BackendClient(settings.api_base_url, repository)
    bot = Bot(settings.telegram_bot_token, default=DefaultBotProperties(parse_mode=ParseMode.HTML))
    dispatcher = Dispatcher(settings=settings, api=api, repository=repository)
    for router in (start.router, conversations.router, notifications.router, auth.router, help_handler.router, messages.router):
        dispatcher.include_router(router)
    tasks = []
    try:
        if repository.get_json("registration_request") and not api.authorized():
            tasks.append(asyncio.create_task(api.resume_registration(settings.poll_interval_seconds)))
        tasks.append(asyncio.create_task(notifications.notification_loop(bot, api, repository, settings)))
        await dispatcher.start_polling(bot)
    finally:
        for task in tasks:
            task.cancel()
        await api.close()
        repository.close()


if __name__ == "__main__":
    asyncio.run(main())
