"""
Structor Cloud API Server - Main Entry Point
"""
import logging
from contextlib import asynccontextmanager

from fastapi import FastAPI

from .config import settings
from .api.v1.router import api_router
from .core.middleware import setup_middleware
from .core.exceptions import setup_exception_handlers
from .dependencies import startup_dependencies, shutdown_dependencies

# Configure logging
logging.basicConfig(
    level=getattr(logging, settings.LOG_LEVEL),
    format="%(asctime)s - %(name)s - %(levelname)s - %(message)s"
)
logger = logging.getLogger(__name__)


@asynccontextmanager
async def lifespan(app: FastAPI):
    """Application lifespan manager"""
    # Startup
    logger.info("Starting Structor Cloud API Server...")
    await startup_dependencies()
    logger.info(f"Server ready on {settings.HOST}:{settings.PORT}")
    yield
    # Shutdown
    logger.info("Shutting down...")
    await shutdown_dependencies()
    logger.info("Shutdown complete")


# Create FastAPI application
app = FastAPI(
    title="Structor AI API",
    description="Cloud API for Revit AI Assistant",
    version="1.0.0",
    lifespan=lifespan
)

# Setup middleware
setup_middleware(app)

# Setup exception handlers
setup_exception_handlers(app)

# Include API routes
app.include_router(api_router, prefix="/api/v1")


if __name__ == "__main__":
    import uvicorn
    uvicorn.run(
        "app.main:app",
        host=settings.HOST,
        port=settings.PORT,
        reload=True
    )
