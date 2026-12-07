from pathlib import Path

from pydantic import field_validator
from pydantic_settings import BaseSettings, SettingsConfigDict


class Settings(BaseSettings):
    telegram_bot_token: str = ""
    api_base_url: str = "http://localhost:5000"
    device_name: str = "Telegram bot"
    poll_interval_seconds: float = 2
    allowed_telegram_ids: str = ""
    bot_data_dir: Path = Path(".telegram_bot")

    model_config = SettingsConfigDict(env_file=".env", env_file_encoding="utf-8", extra="ignore")

    @field_validator("poll_interval_seconds")
    @classmethod
    def positive_poll_interval(cls, value: float) -> float:
        if value <= 0:
            raise ValueError("POLL_INTERVAL_SECONDS must be greater than zero")
        return value

    @property
    def allowed_ids(self) -> set[int]:
        return {int(value.strip()) for value in self.allowed_telegram_ids.split(",") if value.strip()}

    @property
    def database_path(self) -> Path:
        return self.bot_data_dir / "bot.sqlite3"

    @property
    def client_identifier(self) -> str:
        return "screpa-telegram-" + str(self.database_path.resolve())
