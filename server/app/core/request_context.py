"""
Request Context

Provides request-scoped context with correlation IDs and structured logging.
"""
import logging
import uuid
from typing import Optional, Any, Dict
from contextvars import ContextVar
from datetime import datetime
from functools import wraps

from fastapi import Request, Response
from starlette.middleware.base import BaseHTTPMiddleware, RequestResponseEndpoint

# Context variables for request-scoped data
request_id_var: ContextVar[Optional[str]] = ContextVar("request_id", default=None)
session_id_var: ContextVar[Optional[str]] = ContextVar("session_id", default=None)
task_id_var: ContextVar[Optional[str]] = ContextVar("task_id", default=None)
user_id_var: ContextVar[Optional[str]] = ContextVar("user_id", default=None)
is_confirmed_var: ContextVar[bool] = ContextVar("is_confirmed", default=False)


class RequestContext:
    """
    Request context with correlation IDs.
    
    Provides access to request-scoped identifiers for logging and tracing.
    """
    
    @staticmethod
    def get_request_id() -> Optional[str]:
        """Get the current request ID."""
        return request_id_var.get()
    
    @staticmethod
    def set_request_id(request_id: str):
        """Set the current request ID."""
        request_id_var.set(request_id)
    
    @staticmethod
    def get_session_id() -> Optional[str]:
        """Get the current session ID."""
        return session_id_var.get()
    
    @staticmethod
    def set_session_id(session_id: str):
        """Set the current session ID."""
        session_id_var.set(session_id)
    
    @staticmethod
    def get_task_id() -> Optional[str]:
        """Get the current task ID."""
        return task_id_var.get()
    
    @staticmethod
    def set_task_id(task_id: str):
        """Set the current task ID."""
        task_id_var.set(task_id)
    
    @staticmethod
    def get_user_id() -> Optional[str]:
        """Get the current user ID."""
        return user_id_var.get()

    @staticmethod
    def set_user_id(user_id: str):
        """Set the current user ID."""
        user_id_var.set(user_id)

    @staticmethod
    def get_is_confirmed() -> bool:
        """Get whether the current operation is user-confirmed."""
        return is_confirmed_var.get()

    @staticmethod
    def set_is_confirmed(is_confirmed: bool):
        """Set whether the current operation is user-confirmed."""
        is_confirmed_var.set(is_confirmed)

    @staticmethod
    def get_context_dict() -> Dict[str, Any]:
        """Get all context values as a dictionary."""
        return {
            "request_id": request_id_var.get(),
            "session_id": session_id_var.get(),
            "task_id": task_id_var.get(),
            "user_id": user_id_var.get(),
            "is_confirmed": is_confirmed_var.get(),
        }

    @staticmethod
    def clear():
        """Clear all context values."""
        request_id_var.set(None)
        session_id_var.set(None)
        task_id_var.set(None)
        user_id_var.set(None)
        is_confirmed_var.set(False)


class StructuredLogger:
    """
    Logger that automatically includes request context in log messages.
    """
    
    def __init__(self, name: str):
        self._logger = logging.getLogger(name)
    
    def _add_context(self, extra: Dict[str, Any] = None) -> Dict[str, Any]:
        """Add request context to log extra."""
        context = RequestContext.get_context_dict()
        if extra:
            context.update(extra)
        return context
    
    def debug(self, msg: str, extra: Dict[str, Any] = None, **kwargs):
        """Log at DEBUG level with context."""
        self._logger.debug(msg, extra=self._add_context(extra), **kwargs)
    
    def info(self, msg: str, extra: Dict[str, Any] = None, **kwargs):
        """Log at INFO level with context."""
        self._logger.info(msg, extra=self._add_context(extra), **kwargs)
    
    def warning(self, msg: str, extra: Dict[str, Any] = None, **kwargs):
        """Log at WARNING level with context."""
        self._logger.warning(msg, extra=self._add_context(extra), **kwargs)
    
    def error(self, msg: str, extra: Dict[str, Any] = None, **kwargs):
        """Log at ERROR level with context."""
        self._logger.error(msg, extra=self._add_context(extra), **kwargs)
    
    def exception(self, msg: str, extra: Dict[str, Any] = None, **kwargs):
        """Log at ERROR level with exception info and context."""
        self._logger.exception(msg, extra=self._add_context(extra), **kwargs)


class ContextLogFilter(logging.Filter):
    """
    Logging filter that adds request context to log records.
    """
    
    def filter(self, record: logging.LogRecord) -> bool:
        record.request_id = request_id_var.get() or "-"
        record.session_id = session_id_var.get() or "-"
        record.task_id = task_id_var.get() or "-"
        return True


class RequestContextMiddleware(BaseHTTPMiddleware):
    """
    Middleware that sets up request context for each request.
    
    Extracts or generates correlation IDs and sets them in context variables.
    """
    
    CORRELATION_HEADER = "X-Correlation-ID"
    REQUEST_ID_HEADER = "X-Request-ID"
    
    async def dispatch(
        self, request: Request, call_next: RequestResponseEndpoint
    ) -> Response:
        # Extract or generate request ID
        request_id = (
            request.headers.get(self.REQUEST_ID_HEADER) or
            request.headers.get(self.CORRELATION_HEADER) or
            str(uuid.uuid4())
        )
        
        # Set context
        RequestContext.set_request_id(request_id)
        
        # Extract session_id from path or body if available
        if "/sessions/" in request.url.path:
            parts = request.url.path.split("/sessions/")
            if len(parts) > 1:
                session_part = parts[1].split("/")[0]
                RequestContext.set_session_id(session_part)
        
        if "/tasks/" in request.url.path:
            parts = request.url.path.split("/tasks/")
            if len(parts) > 1:
                task_part = parts[1].split("/")[0]
                RequestContext.set_task_id(task_part)
        
        # Log request start
        logger = StructuredLogger(__name__)
        start_time = datetime.utcnow()
        logger.info(
            f"Request started: {request.method} {request.url.path}",
            extra={"method": request.method, "path": request.url.path}
        )
        
        try:
            # Process request
            response = await call_next(request)
            
            # Add correlation headers to response
            response.headers[self.REQUEST_ID_HEADER] = request_id
            
            # Log request completion
            duration_ms = (datetime.utcnow() - start_time).total_seconds() * 1000
            logger.info(
                f"Request completed: {response.status_code} in {duration_ms:.2f}ms",
                extra={
                    "status_code": response.status_code,
                    "duration_ms": duration_ms
                }
            )
            
            return response
            
        except Exception as e:
            duration_ms = (datetime.utcnow() - start_time).total_seconds() * 1000
            logger.exception(
                f"Request failed: {str(e)} after {duration_ms:.2f}ms",
                extra={"duration_ms": duration_ms}
            )
            raise
            
        finally:
            # Clear context
            RequestContext.clear()


def setup_structured_logging(log_level: str = "INFO"):
    """
    Configure structured logging with context filter.
    
    Sets up a JSON-like log format that includes request context.
    """
    # Create formatter with context fields
    log_format = (
        "%(asctime)s | %(levelname)-8s | "
        "req=%(request_id)s sess=%(session_id)s task=%(task_id)s | "
        "%(name)s | %(message)s"
    )
    
    # Configure root logger
    handler = logging.StreamHandler()
    handler.setFormatter(logging.Formatter(log_format))
    handler.addFilter(ContextLogFilter())
    
    root_logger = logging.getLogger()
    root_logger.handlers = [handler]
    root_logger.setLevel(getattr(logging, log_level.upper()))
    
    # Reduce noise from third-party loggers
    logging.getLogger("uvicorn.access").setLevel(logging.WARNING)
    logging.getLogger("httpx").setLevel(logging.WARNING)


def get_logger(name: str) -> StructuredLogger:
    """Get a structured logger with context support."""
    return StructuredLogger(name)

