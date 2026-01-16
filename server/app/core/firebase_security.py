"""
Firebase Authentication for FastAPI.

Provides FastAPI dependencies for verifying Firebase ID tokens
from Authorization: Bearer <token> headers.
"""
import asyncio
import logging
from typing import Any, Dict
from fastapi import HTTPException, Security
from fastapi.security import HTTPAuthorizationCredentials, HTTPBearer
from firebase_admin import auth

from ..firebase_config import get_firebase_app
from ..config import settings

logger = logging.getLogger(__name__)
bearer_scheme = HTTPBearer(auto_error=False)


def _verify_token_sync(token: str, check_revoked: bool = False) -> Dict[str, Any]:
    """Synchronous token verification - runs in thread pool."""
    get_firebase_app()  # Ensure initialized
    return auth.verify_id_token(token, check_revoked=check_revoked)


async def verify_firebase_token(
    credentials: HTTPAuthorizationCredentials = Security(bearer_scheme)
) -> Dict[str, Any]:
    """
    Verify Firebase ID token from Authorization: Bearer <token>.

    This is a FastAPI dependency that extracts and validates the Firebase
    ID token from the request headers.

    Token verification runs in a thread pool to avoid blocking the event loop.

    Returns:
        Decoded token claims including 'uid', 'email', etc.

    Raises:
        HTTPException: 401 for invalid/expired/revoked tokens
        HTTPException: 503 if Firebase is not configured
    """
    if not settings.is_firebase_configured():
        raise HTTPException(
            status_code=503,
            detail="Authentication service unavailable: Firebase not configured"
        )

    if not credentials:
        raise HTTPException(
            status_code=401,
            detail="Missing Authorization bearer token"
        )

    if credentials.scheme.lower() != "bearer":
        raise HTTPException(status_code=401, detail="Invalid auth scheme")

    try:
        # Run synchronous Firebase verification in thread pool to avoid blocking
        # Use check_revoked=False for performance (revocation check is network call)
        # Token expiry is still validated; revocation check can be done separately
        decoded_token = await asyncio.to_thread(
            _verify_token_sync,
            credentials.credentials,
            check_revoked=False  # Performance: skip network call for revocation
        )

        if not decoded_token.get('uid'):
            raise HTTPException(status_code=401, detail="Invalid Firebase token: missing uid")

        return decoded_token

    except auth.ExpiredIdTokenError:
        raise HTTPException(status_code=401, detail="Firebase token expired")
    except auth.RevokedIdTokenError:
        raise HTTPException(status_code=401, detail="Firebase token revoked")
    except auth.InvalidIdTokenError as e:
        raise HTTPException(status_code=401, detail=f"Invalid Firebase token: {e}")
    except auth.UserDisabledError:
        raise HTTPException(status_code=401, detail="User account is disabled")
    except auth.CertificateFetchError as e:
        logger.error(f"Firebase certificate fetch failed: {e}")
        raise HTTPException(status_code=503, detail="Authentication service temporarily unavailable")
    except Exception as e:
        logger.error(f"Firebase token verification failed: {e}")
        raise HTTPException(status_code=401, detail=f"Authentication failed: {e}")


def get_user_id(claims: dict) -> str:
    """
    Extract Firebase user ID from verified token claims.

    Args:
        claims: Decoded token claims from verify_firebase_token

    Returns:
        Firebase Auth UID
    """
    return claims['uid']


def get_user_email(claims: dict) -> str | None:
    """
    Extract user email from verified token claims.

    Args:
        claims: Decoded token claims from verify_firebase_token

    Returns:
        User email or None if not present
    """
    return claims.get('email')


def is_email_verified(claims: dict) -> bool:
    """
    Check if user's email is verified.

    Args:
        claims: Decoded token claims from verify_firebase_token

    Returns:
        True if email is verified
    """
    return claims.get('email_verified', False)


def get_custom_claims(claims: dict) -> dict:
    """
    Extract custom claims from token (e.g., admin, plan type).

    Custom claims are set via Firebase Admin SDK and can be used
    for role-based access control.

    Args:
        claims: Decoded token claims from verify_firebase_token

    Returns:
        Dictionary of custom claims (excludes standard JWT claims)
    """
    standard_claims = {
        'iss', 'aud', 'auth_time', 'user_id', 'sub', 'iat', 'exp',
        'email', 'email_verified', 'firebase', 'uid'
    }
    return {k: v for k, v in claims.items() if k not in standard_claims}
