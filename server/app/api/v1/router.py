"""
API v1 router - combines all endpoint routers
"""
from fastapi import APIRouter

from .endpoints.health import router as health_router
from .endpoints.sessions import router as sessions_router
from .endpoints.chat import router as chat_router
from .endpoints.tasks import router as tasks_router
from .endpoints.conversations import router as conversations_router
from .endpoints.auth import router as auth_router
from .endpoints.feedback import router as feedback_router

api_router = APIRouter()

# Include all endpoint routers
api_router.include_router(health_router)
api_router.include_router(sessions_router)
api_router.include_router(tasks_router)
api_router.include_router(conversations_router)
api_router.include_router(auth_router)
api_router.include_router(feedback_router)

# DEPRECATED: Legacy chat API - will be removed in v2.0
# New clients should use /tasks endpoint instead
api_router.include_router(chat_router)
