"""
Configuration for Structor Cloud API Server
"""
import logging
from typing import Optional
from dotenv import load_dotenv
from pydantic_settings import BaseSettings
from pydantic import field_validator

# Load environment variables into os.environ
load_dotenv()

logger = logging.getLogger(__name__)


class Settings(BaseSettings):
    """Application settings loaded from environment variables"""

    # Gemini API
    GEMINI_API_KEY: str = ""
    GEMINI_MODEL: str = "gemini-3-flash-preview"

    # Pinecone Vector Database (for tool selection)
    PINECONE_API_KEY: str = ""
    PINECONE_INDEX_NAME: str = "structor-index"

    # Embedding settings (Gemini embeddings for tool selection)
    EMBEDDING_MODEL: str = "gemini-embedding-001"
    EMBEDDING_DIMENSIONALITY: int = 3072  # Max quality for best accuracy
    TOOL_SELECTOR_TOP_K: int = 30  # Tools to pass to LLM

    # Agent execution settings
    TOOL_TIMEOUT_SECONDS: int = 60  # Timeout for Revit tool execution
    CONTEXT_WINDOW_MESSAGES: int = 10  # Number of messages to load for context
    
    @field_validator("GEMINI_API_KEY")
    @classmethod
    def validate_gemini_api_key(cls, v: str) -> str:
        if not v or v == "your_gemini_api_key_here":
            raise ValueError(
                "GEMINI_API_KEY environment variable is required. "
                "Set it in .env file or Cloud Run secrets."
            )
        return v

    @field_validator("PINECONE_API_KEY")
    @classmethod
    def validate_pinecone_api_key(cls, v: str) -> str:
        if not v or v == "your_pinecone_api_key_here":
            raise ValueError(
                "PINECONE_API_KEY environment variable is required. "
                "Set it in .env file or Cloud Run secrets."
            )
        return v

    # Server settings
    HOST: str = "0.0.0.0"
    PORT: int = 8000

    # Session settings
    SESSION_TTL_MINUTES: int = 60
    MAX_SESSIONS: int = 100

    # Logging
    LOG_LEVEL: str = "INFO"

    # Firebase Configuration
    FIREBASE_PROJECT_ID: str = "structor-10d26"
    FIREBASE_SERVICE_ACCOUNT_PATH: str = ""  # Path to service account JSON (optional on Cloud Run)

    # Firebase Data Connect Configuration
    # Uses GraphQL over HTTP - no direct database connection needed
    DATA_CONNECT_LOCATION: str = "us-central1"
    DATA_CONNECT_SERVICE_ID: str = "structor"

    def is_dataconnect_configured(self) -> bool:
        """Check if Data Connect is properly configured."""
        return bool(self.FIREBASE_PROJECT_ID and self.DATA_CONNECT_SERVICE_ID)

    def is_firebase_configured(self) -> bool:
        """Check if Firebase is properly configured."""
        return bool(self.FIREBASE_PROJECT_ID)

    def is_firebase_auth_configured(self) -> bool:
        """Check if Firebase Auth is properly configured."""
        return self.is_firebase_configured()

    class Config:
        env_file = ".env"
        case_sensitive = True
        extra = "ignore"  # Allow extra env vars (e.g., Firebase client config)


try:
    settings = Settings()
except Exception as e:
    logger.critical(f"Configuration error: {e}")
    raise
