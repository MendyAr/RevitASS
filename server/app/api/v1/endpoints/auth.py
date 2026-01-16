"""
Authentication endpoints for Revit license linking.

Links Firebase Auth accounts to Autodesk/Revit licenses
to prevent account sharing across multiple machines.
"""
import logging
from fastapi import APIRouter, Depends, HTTPException
from pydantic import BaseModel

from ....core.firebase_security import verify_firebase_token
from ....db import get_dataconnect_repository
from ....config import settings

router = APIRouter(prefix="/auth", tags=["auth"])
logger = logging.getLogger(__name__)


class LinkRevitRequest(BaseModel):
    """Request to link Revit/Autodesk account."""
    autodesk_id: str
    autodesk_username: str | None = None


def get_user_id(claims: dict = Depends(verify_firebase_token)) -> str:
    """Dependency to get user_id from Firebase token."""
    return claims["uid"]


@router.post("/link-revit")
async def link_revit_account(
    request: LinkRevitRequest,
    user_id: str = Depends(get_user_id),
):
    """
    Link Autodesk/Revit account to Firebase user.

    This prevents:
    - Same Firebase account on multiple Revit licenses
    - Same Revit license linked to multiple Firebase accounts

    The Autodesk ID comes from Revit's Application.LoginUserId property.
    """
    if not request.autodesk_id:
        raise HTTPException(400, "Autodesk ID is required")

    repo = get_dataconnect_repository(user_id)

    # Check if this Autodesk ID is already linked to another user
    existing_user = await repo.get_user_by_autodesk_id(request.autodesk_id)
    if existing_user and existing_user.get("id") != user_id:
        logger.warning(
            f"Autodesk ID {request.autodesk_id} already linked to user {existing_user.get('id')}, "
            f"rejecting link attempt from {user_id}"
        )
        raise HTTPException(
            409,
            "This Revit license is already linked to another Structor account. "
            "Please use that account or contact support."
        )

    # Check if user already has a different Autodesk ID linked
    current_user = await repo.get_user()
    if current_user:
        current_autodesk_id = current_user.get("autodeskId")
        if current_autodesk_id and current_autodesk_id != request.autodesk_id:
            logger.warning(
                f"User {user_id} already has Autodesk ID {current_autodesk_id}, "
                f"rejecting new link to {request.autodesk_id}"
            )
            raise HTTPException(
                409,
                "Your Structor account is already linked to a different Revit license. "
                "Please contact support if you need to change it."
            )

    # Link the account
    success = await repo.link_autodesk_account(
        autodesk_id=request.autodesk_id,
        autodesk_username=request.autodesk_username
    )

    if not success:
        raise HTTPException(500, "Failed to link Revit account")

    logger.info(f"Linked Autodesk ID {request.autodesk_id} to user {user_id}")

    return {
        "status": "linked",
        "autodesk_id": request.autodesk_id,
        "autodesk_username": request.autodesk_username
    }


@router.get("/revit-status")
async def get_revit_link_status(
    user_id: str = Depends(get_user_id),
):
    """
    Get the current Revit link status for the user.

    Returns the linked Autodesk ID if any.
    """
    repo = get_dataconnect_repository(user_id)
    user = await repo.get_user()

    if not user:
        return {
            "linked": False,
            "autodesk_id": None,
            "autodesk_username": None
        }

    return {
        "linked": bool(user.get("autodeskId")),
        "autodesk_id": user.get("autodeskId"),
        "autodesk_username": user.get("autodeskUsername")
    }
