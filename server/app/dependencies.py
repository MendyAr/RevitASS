"""
Dependency injection for FastAPI
"""
from functools import lru_cache

from .services.session_manager import SessionManager
from .services.gemini_client import GeminiClient
from .config import settings

# Singleton instances
_session_manager: SessionManager = None
_gemini_client: GeminiClient = None


def get_session_manager() -> SessionManager:
    """Get the singleton SessionManager instance"""
    global _session_manager
    if _session_manager is None:
        _session_manager = SessionManager(
            ttl_minutes=settings.SESSION_TTL_MINUTES,
            max_sessions=settings.MAX_SESSIONS
        )
    return _session_manager


def get_gemini_client() -> GeminiClient:
    """Get the singleton GeminiClient instance"""
    global _gemini_client
    if _gemini_client is None:
        _gemini_client = GeminiClient()
    return _gemini_client


async def startup_dependencies():
    """Initialize dependencies on startup"""
    session_manager = get_session_manager()
    await session_manager.start_cleanup_task()


async def shutdown_dependencies():
    """Cleanup dependencies on shutdown"""
    if _session_manager:
        await _session_manager.stop_cleanup_task()
