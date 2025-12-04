"""
Health check endpoint
"""
from fastapi import APIRouter
from datetime import datetime

from ....models.responses import HealthResponse

router = APIRouter(tags=["health"])


@router.get("/health", response_model=HealthResponse)
async def health_check():
    """
    Health check endpoint - returns server status.
    No authentication required.
    """
    return HealthResponse(
        status="healthy",
        version="1.0.0",
        timestamp=datetime.utcnow()
    )
