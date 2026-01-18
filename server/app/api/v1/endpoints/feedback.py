"""
Feedback endpoints for collecting user feedback on AI responses.

Feedback is stored in Firestore (not Data Connect) for easy querying and analytics.
"""
import logging
from datetime import datetime, timezone
from fastapi import APIRouter, Depends, HTTPException

from ....core.firebase_security import verify_firebase_token
from ....db.firebase_repository import FirebaseRepository
from ....models.requests import SubmitFeedbackRequest
from ....models.responses import FeedbackResponse

router = APIRouter(prefix="/feedback", tags=["feedback"])
logger = logging.getLogger(__name__)


def get_user_id(claims: dict = Depends(verify_firebase_token)) -> str:
    """Dependency to get user_id from Firebase token."""
    return claims["uid"]


def get_firebase_repo(user_id: str = Depends(get_user_id)) -> FirebaseRepository:
    """Dependency to get FirebaseRepository scoped to user."""
    return FirebaseRepository(user_id)


@router.post("", response_model=FeedbackResponse, status_code=201)
async def submit_feedback(
    request: SubmitFeedbackRequest,
    user_id: str = Depends(get_user_id),
    repo: FirebaseRepository = Depends(get_firebase_repo),
):
    """
    Submit feedback on an AI response.

    Stores the feedback in Firestore with the last 10 messages as context
    for understanding what led to the rated response.
    """
    # Validate rating
    if request.rating not in ("positive", "negative"):
        raise HTTPException(400, "Rating must be 'positive' or 'negative'")

    # Convert context messages to dict format
    context_messages = [
        {"role": msg.role, "content": msg.content}
        for msg in request.context_messages
    ]

    try:
        feedback_id = await repo.create_feedback(
            conversation_id=request.conversation_id,
            message_content=request.message_content,
            rating=request.rating,
            context_messages=context_messages,
            comment=request.comment,
        )

        logger.info(
            f"Feedback submitted: user={user_id}, conversation={request.conversation_id}, "
            f"rating={request.rating}, has_comment={bool(request.comment)}"
        )

        return FeedbackResponse(
            id=feedback_id,
            created_at=datetime.now(timezone.utc),
        )

    except Exception as e:
        logger.error(f"Failed to submit feedback: {e}")
        raise HTTPException(500, "Failed to submit feedback")
