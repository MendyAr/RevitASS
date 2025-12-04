"""
Configuration for Structor Cloud API Server
"""
from pydantic_settings import BaseSettings


class Settings(BaseSettings):
    """Application settings loaded from environment variables"""

    # Gemini API
    GEMINI_API_KEY: str
    GEMINI_MODEL: str = "gemini-2.5-flash"

    # Client Authentication
    STRUCTOR_API_KEY: str

    # Server settings
    HOST: str = "0.0.0.0"
    PORT: int = 8000

    # Session settings
    SESSION_TTL_MINUTES: int = 60
    MAX_SESSIONS: int = 100

    # Logging
    LOG_LEVEL: str = "INFO"

    class Config:
        env_file = ".env"
        case_sensitive = True


settings = Settings()
