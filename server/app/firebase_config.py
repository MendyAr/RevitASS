"""
Firebase Admin SDK configuration for FastAPI backend.

Initializes Firebase Admin SDK with service account credentials
and provides async Firestore client access.
"""
import logging
from typing import Optional
import firebase_admin
from firebase_admin import credentials, firestore, auth
from google.cloud.firestore import AsyncClient

from .config import settings

logger = logging.getLogger(__name__)

_firebase_app: Optional[firebase_admin.App] = None
_firestore_client: Optional[AsyncClient] = None


def get_firebase_app() -> firebase_admin.App:
    """
    Initialize and return Firebase Admin app.

    Uses service account credentials from file path or
    Application Default Credentials (for Cloud Run).
    """
    global _firebase_app
    if _firebase_app is None:
        if not settings.is_firebase_configured():
            raise RuntimeError(
                "Firebase not configured. Set FIREBASE_PROJECT_ID environment variable."
            )

        try:
            if settings.FIREBASE_SERVICE_ACCOUNT_PATH:
                cred = credentials.Certificate(settings.FIREBASE_SERVICE_ACCOUNT_PATH)
                logger.info(f"Using service account from: {settings.FIREBASE_SERVICE_ACCOUNT_PATH}")
            else:
                # Use Application Default Credentials (Cloud Run, GCE, etc.)
                cred = credentials.ApplicationDefault()
                logger.info("Using Application Default Credentials")

            _firebase_app = firebase_admin.initialize_app(cred, {
                'projectId': settings.FIREBASE_PROJECT_ID,
            })
            logger.info(f"Firebase Admin initialized for project: {settings.FIREBASE_PROJECT_ID}")
        except Exception as e:
            logger.error(f"Failed to initialize Firebase Admin SDK: {e}")
            raise

    return _firebase_app


def get_firestore_client() -> AsyncClient:
    """
    Get async Firestore client.

    Ensures Firebase is initialized before creating client.
    """
    global _firestore_client
    if _firestore_client is None:
        get_firebase_app()  # Ensure Firebase is initialized
        _firestore_client = AsyncClient(project=settings.FIREBASE_PROJECT_ID)
        logger.info("Firestore async client initialized")
    return _firestore_client


def get_sync_firestore_client():
    """
    Get synchronous Firestore client for simple operations.
    """
    get_firebase_app()  # Ensure Firebase is initialized
    return firestore.client()


async def close_firestore():
    """Close Firestore client on shutdown."""
    global _firestore_client
    if _firestore_client:
        _firestore_client.close()
        _firestore_client = None
        logger.info("Firestore client closed")


def verify_firebase_id_token(id_token: str, check_revoked: bool = True) -> dict:
    """
    Verify a Firebase ID token.

    Args:
        id_token: The ID token string from client
        check_revoked: Whether to check if token was revoked

    Returns:
        Decoded token claims including 'uid'

    Raises:
        Various firebase_admin.auth exceptions on failure
    """
    get_firebase_app()  # Ensure Firebase is initialized
    return auth.verify_id_token(id_token, check_revoked=check_revoked)
