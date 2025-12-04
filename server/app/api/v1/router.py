"""
API v1 router - combines all endpoint routers
"""
from fastapi import APIRouter

from .endpoints.health import router as health_router
from .endpoints.sessions import router as sessions_router
from .endpoints.chat import router as chat_router

api_router = APIRouter()

# Include all endpoint routers
api_router.include_router(health_router)
api_router.include_router(sessions_router)
api_router.include_router(chat_router)
