"""
Dependency injection for FastAPI
"""
import logging
from functools import lru_cache

from .services.session_manager import SessionManager
from .services.gemini_client import GeminiClient
from .config import settings

logger = logging.getLogger(__name__)

# Singleton instances
_session_manager: SessionManager = None
_gemini_client: GeminiClient = None
_agent_system_initialized: bool = False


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
    global _agent_system_initialized
    
    # Start session manager cleanup task
    session_manager = get_session_manager()
    await session_manager.start_cleanup_task()
    
    # Eagerly initialize Gemini client to fail fast if API key is invalid
    try:
        gemini_client = get_gemini_client()
        logger.info(f"Gemini client ready with model: {gemini_client.model_name}")
    except Exception as e:
        logger.error(f"CRITICAL: Gemini client initialization failed: {e}")
        raise  # Fail startup if Gemini cannot be initialized
    
    # Initialize PostgreSQL (Data Connect) - primary database
    try:
        from .db import init_db as init_postgres_db
        if await init_postgres_db():
            logger.info("PostgreSQL database (Data Connect) initialized")
        else:
            logger.info("PostgreSQL not configured, using Firestore fallback")
    except Exception as e:
        logger.warning(f"PostgreSQL initialization failed: {e}")
    
    # Initialize agent system v3 (Pinecone + single LLM)
    try:
        from .agents_v3 import get_structor_llm
        llm = get_structor_llm()
        _agent_system_initialized = True
        logger.info(f"Structor LLM v3 initialized with model: {llm.model_name}")
    except Exception as e:
        logger.warning(f"Structor LLM v3 initialization skipped: {e}")
        _agent_system_initialized = False


async def shutdown_dependencies():
    """Cleanup dependencies on shutdown"""
    if _session_manager:
        await _session_manager.stop_cleanup_task()

    # Close PostgreSQL connections
    try:
        from .db import close_db
        await close_db()
    except Exception as e:
        logger.warning(f"Error closing database: {e}")
