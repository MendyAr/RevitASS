"""
Configuration for MCP Server
"""
from pydantic_settings import BaseSettings
from typing import Optional


class Settings(BaseSettings):
    """Application settings"""

    # Gemini API
    GEMINI_API_KEY: str = "AIzaSyAHEYzqnkuwMQxfAP_AGGuFEppDKCXGCgA"
    GEMINI_MODEL: str = "gemini-3-pro-preview"

    # Server settings
    HOST: str = "localhost"
    PORT: int = 8765

    # WebSocket
    WS_TIMEOUT: int = 300  # 5 minutes

    # Logging
    LOG_LEVEL: str = "INFO"

    class Config:
        env_file = ".env"
        case_sensitive = True


settings = Settings()
