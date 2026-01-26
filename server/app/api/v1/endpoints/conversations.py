"""
Conversation management endpoints for chat history UI.

Provides CRUD operations for conversations and messages,
enabling the ChatGPT-style chat history sidebar.
"""
from datetime import timedelta
from typing import List
from fastapi import APIRouter, Depends, HTTPException
import logging

from ....models.responses import (
    ConversationSummary,
    ConversationDetail,
    MessageInfo,
    SessionResponse,
)
from ....models.requests import (
    ResumeConversationRequest,
    UpdateConversationRequest,
)
from ....core.firebase_security import verify_firebase_token
from ....db import get_dataconnect_repository
from ....dependencies import get_session_manager
from ....config import settings
from ....agents_v3.llm import get_structor_llm

router = APIRouter(prefix="/conversations", tags=["conversations"])
logger = logging.getLogger(__name__)


def get_user_id(claims: dict = Depends(verify_firebase_token)) -> str:
    """Dependency to get user_id from Firebase token."""
    return claims["uid"]


def get_repository(user_id: str):
    """Get Data Connect repository."""
    return get_dataconnect_repository(user_id)


@router.get("", response_model=List[ConversationSummary])
async def list_conversations(
    limit: int = 50,
    user_id: str = Depends(get_user_id),
):
    """
    List user's conversations for chat history sidebar.

    Returns conversations sorted by most recently updated.
    """
    repo = get_repository(user_id)
    conversations = await repo.get_conversations(limit=limit)

    return [
        ConversationSummary(
            id=str(c.id),
            title=c.title,
            created_at=c.created_at,
            updated_at=c.updated_at,
        )
        for c in conversations
    ]


@router.get("/{conversation_id}", response_model=ConversationDetail)
async def get_conversation(
    conversation_id: str,
    message_limit: int = 100,
    user_id: str = Depends(get_user_id),
):
    """
    Get conversation with full message history.

    Returns the conversation details and all messages.
    """
    repo = get_repository(user_id)
    conv = await repo.get_conversation_with_messages(conversation_id, message_limit=message_limit)

    if not conv:
        raise HTTPException(status_code=404, detail="Conversation not found")

    return ConversationDetail(
        id=str(conv.id),
        title=conv.title,
        created_at=conv.created_at,
        updated_at=conv.updated_at,
        messages=[
            MessageInfo(
                role=m.role.value,
                content=m.content,
                created_at=m.created_at,
            )
            for m in conv.messages
        ],
    )


@router.post("/{conversation_id}/resume", response_model=SessionResponse)
async def resume_conversation(
    conversation_id: str,
    request: ResumeConversationRequest,
    user_id: str = Depends(get_user_id),
):
    """
    Resume an existing conversation.

    Creates a new session linked to the existing conversation,
    allowing the user to continue where they left off.
    """
    repo = get_repository(user_id)
    conv = await repo.get_conversation(conversation_id)

    if not conv:
        raise HTTPException(status_code=404, detail="Conversation not found")

    # Create new SessionManager session linked to existing conversation
    session_manager = get_session_manager()
    session = session_manager.create_session(
        project_context=request.project_context or "",
        language=request.preferred_language or "en",
        device_id=user_id,
        conversation_id=conversation_id,
    )

    logger.info(
        f"Resumed conversation {conversation_id} with session {session.session_id}"
    )

    return SessionResponse(
        session_id=session.session_id,
        created_at=session.created_at,
        expires_at=session.created_at + timedelta(minutes=settings.SESSION_TTL_MINUTES),
    )


@router.patch("/{conversation_id}")
async def update_conversation(
    conversation_id: str,
    request: UpdateConversationRequest,
    user_id: str = Depends(get_user_id),
):
    """
    Update conversation title.

    Can be used for auto-generated titles based on first message
    or user-provided custom titles.
    """
    repo = get_repository(user_id)
    success = await repo.update_conversation_title(conversation_id, request.title)

    if not success:
        raise HTTPException(status_code=404, detail="Conversation not found")

    return {"status": "updated", "title": request.title}


@router.delete("/{conversation_id}")
async def delete_conversation(
    conversation_id: str,
    user_id: str = Depends(get_user_id),
):
    """
    Delete a conversation and all its messages.

    This action is irreversible. All messages and tasks
    associated with this conversation will be deleted.
    """
    repo = get_repository(user_id)
    success = await repo.delete_conversation(conversation_id)

    if not success:
        raise HTTPException(status_code=404, detail="Conversation not found")

    # Clean up LLM state (chat + domain tracking)
    llm = get_structor_llm()
    llm.delete_session(conversation_id)

    logger.info(f"Deleted conversation {conversation_id} for user {user_id}")

    return {"status": "deleted"}
