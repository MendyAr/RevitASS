"""
Custom exception handlers
"""
from fastapi import FastAPI, Request
from fastapi.responses import JSONResponse
import logging

logger = logging.getLogger(__name__)


class SessionNotFoundError(Exception):
    """Raised when a session is not found"""
    def __init__(self, session_id: str):
        self.session_id = session_id
        super().__init__(f"Session not found: {session_id}")


class SessionExpiredError(Exception):
    """Raised when a session has expired"""
    def __init__(self, session_id: str):
        self.session_id = session_id
        super().__init__(f"Session expired: {session_id}")


def setup_exception_handlers(app: FastAPI):
    """Setup custom exception handlers for the app"""

    @app.exception_handler(SessionNotFoundError)
    async def session_not_found_handler(request: Request, exc: SessionNotFoundError):
        return JSONResponse(
            status_code=404,
            content={"detail": str(exc)}
        )

    @app.exception_handler(SessionExpiredError)
    async def session_expired_handler(request: Request, exc: SessionExpiredError):
        return JSONResponse(
            status_code=410,
            content={"detail": str(exc)}
        )

    @app.exception_handler(Exception)
    async def generic_exception_handler(request: Request, exc: Exception):
        # Log full traceback for debugging
        logger.error(
            f"Unhandled exception on {request.method} {request.url.path}: {exc}",
            exc_info=True
        )
        
        # Import settings here to avoid circular imports
        from ..config import settings
        
        # In DEBUG mode, expose actual error details for troubleshooting
        if settings.LOG_LEVEL == "DEBUG":
            return JSONResponse(
                status_code=500,
                content={
                    "detail": str(exc),
                    "type": type(exc).__name__,
                    "path": str(request.url.path)
                }
            )
        
        return JSONResponse(
            status_code=500,
            content={"detail": "Internal server error"}
        )
