"""
Session management endpoints
"""
from fastapi import APIRouter, Depends, HTTPException
from datetime import datetime, timedelta
from typing import Optional
import logging
import asyncio
from firebase_admin import auth

from ....models.requests import CreateSessionRequest
from ....models.responses import SessionResponse
from ....core.firebase_security import verify_firebase_token
from ....dependencies import get_session_manager, get_gemini_client
from ....services.session_manager import SessionManager
from ....services.gemini_client import GeminiClient
from ....db import get_dataconnect_repository
from ....config import settings
from ....firebase_config import get_firebase_app

router = APIRouter(prefix="/sessions", tags=["sessions"])
logger = logging.getLogger(__name__)


def _check_user_sync(user_id: str) -> bool:
    """Sync helper to check user exists in Firebase Auth."""
    get_firebase_app()  # Ensure initialized
    auth.get_user(user_id)
    return True


async def verify_user_exists(user_id: str) -> bool:
    """
    Verify user still exists in Firebase Auth.

    Tokens remain valid for ~1 hour after account deletion.
    This check catches deleted accounts immediately.
    """
    try:
        # Run sync Firebase call in thread pool
        return await asyncio.to_thread(_check_user_sync, user_id)
    except auth.UserNotFoundError:
        logger.warning(f"User {user_id} not found in Firebase Auth (deleted?)")
        return False
    except Exception as e:
        logger.error(f"Error verifying user {user_id}: {e}")
        # On error, allow through (fail open for availability)
        return True


@router.post("", response_model=SessionResponse)
async def create_session(
    request: CreateSessionRequest,
    claims: dict = Depends(verify_firebase_token),
    session_manager: SessionManager = Depends(get_session_manager)
):
    """
    Create a new chat session with project context.

    The session stores conversation history and project metadata.
    Sessions expire after SESSION_TTL_MINUTES of inactivity.

    Conversations are persisted for the authenticated Firebase user.
    """
    user_id = claims["uid"]
    conversation_id: Optional[str] = None

    # Verify user still exists in Firebase Auth (catches deleted accounts)
    if not await verify_user_exists(user_id):
        raise HTTPException(
            status_code=401,
            detail="User account has been deleted. Please sign in again."
        )

    try:
        repo = get_dataconnect_repository(user_id)
        # Ensure user exists in Data Connect before creating conversation
        await repo.ensure_user_exists()
        conversation = await repo.create_conversation(title="Chat")
        conversation_id = str(conversation.id)
        logger.info(f"Created Data Connect conversation {conversation_id} for user {user_id}")
    except Exception as e:
        logger.error(f"Failed to create Data Connect conversation: {e}")
        raise

    session = session_manager.create_session(
        project_context=request.project_context,
        language=request.preferred_language,
        device_id=user_id,
        conversation_id=conversation_id
    )

    return SessionResponse(
        session_id=session.session_id,
        created_at=session.created_at,
        expires_at=session.created_at + timedelta(minutes=settings.SESSION_TTL_MINUTES)
    )


@router.delete("/{session_id}")
async def delete_session(
    session_id: str,
    _: dict = Depends(verify_firebase_token),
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
