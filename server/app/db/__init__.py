"""
Database Layer - Firebase Data Connect (Primary) and Firestore (Legacy).

Data Connect uses GraphQL over HTTP to access PostgreSQL (Cloud SQL).
No SQLAlchemy or direct database connections needed.

Primary: DataConnectRepository (via GraphQL HTTP client)
Legacy: FirebaseRepository (Firestore) - being phased out
"""
from .models import (
    TaskStatus,
    MessageRole,
    PlanType,
    License,
    Device,
    ActiveSession,
    Conversation,
    Message,
    Task,
    ConversationCreate,
    MessageCreate,
    TaskCreate,
    TaskResponse,
    ConversationWithMessages,
)

# Data Connect Repository (Primary - GraphQL over HTTP)
from .dataconnect_client import (
    DataConnectClient,
    DataConnectError,
    get_dataconnect_client,
    close_dataconnect_client,
)
from .dataconnect_repository import (
    DataConnectRepository,
    get_dataconnect_repository,
)

# Firebase Repository (Legacy - will be removed)
from .firebase_repository import FirebaseRepository, get_firebase_repository


def get_repository(user_id: str):
    """Get Data Connect repository for user."""
    return get_dataconnect_repository(user_id)


async def init_db() -> bool:
    """Initialize database connection (Data Connect client)."""
    try:
        client = get_dataconnect_client()
        return client is not None
    except Exception:
        return False


async def close_db() -> None:
    """Close database connection."""
    await close_dataconnect_client()


__all__ = [
    # Enums
    "TaskStatus",
    "MessageRole",
    "PlanType",
    # Models
    "License",
    "Device",
    "ActiveSession",
    "Conversation",
    "Message",
    "Task",
    # Request/Response
    "ConversationCreate",
    "MessageCreate",
    "TaskCreate",
    "TaskResponse",
    "ConversationWithMessages",
    # Data Connect (Primary)
    "DataConnectClient",
    "DataConnectError",
    "get_dataconnect_client",
    "close_dataconnect_client",
    "DataConnectRepository",
    "get_dataconnect_repository",
    # Firebase Repository (Legacy)
    "FirebaseRepository",
    "get_firebase_repository",
    # Unified Repository Helper
    "get_repository",
    # Lifecycle
    "init_db",
    "close_db",
]
