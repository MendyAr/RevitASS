"""
Session management endpoints
"""
from fastapi import APIRouter, Depends, HTTPException
from datetime import datetime, timedelta

from ....models.requests import CreateSessionRequest
from ....models.responses import SessionResponse
from ....core.security import verify_api_key
from ....dependencies import get_session_manager, get_gemini_client
from ....services.session_manager import SessionManager
from ....services.gemini_client import GeminiClient
from ....config import settings

router = APIRouter(prefix="/sessions", tags=["sessions"])


@router.post("", response_model=SessionResponse)
async def create_session(
    request: CreateSessionRequest,
    _: str = Depends(verify_api_key),
    session_manager: SessionManager = Depends(get_session_manager)
):
    """
    Create a new chat session with project context.

    The session stores conversation history and project metadata.
    Sessions expire after SESSION_TTL_MINUTES of inactivity.
    """
    session = session_manager.create_session(
        project_context=request.project_context,
        language=request.preferred_language
    )

    return SessionResponse(
        session_id=session.session_id,
        created_at=session.created_at,
        expires_at=session.created_at + timedelta(minutes=settings.SESSION_TTL_MINUTES)
    )


@router.delete("/{session_id}")
async def delete_session(
    session_id: str,
    _: str = Depends(verify_api_key),
    session_manager: SessionManager = Depends(get_session_manager),
    gemini_client: GeminiClient = Depends(get_gemini_client)
):
    """
    Delete a session and free resources.
    Also cleans up the Gemini chat instance for this session.
    """
    success = session_manager.delete_session(session_id)
    if not success:
        raise HTTPException(status_code=404, detail="Session not found")

    # Clean up Gemini history for this session
    gemini_client.delete_session(session_id)

    return {"status": "deleted"}
