"""
Database Models (Pydantic)

Pydantic models for Firestore collections.
"""
from datetime import datetime
from enum import Enum
from typing import Optional, List
from pydantic import BaseModel, Field
from uuid import UUID


# ============================================
# ENUMS
# ============================================

class PlanType(str, Enum):
    """Subscription plan types."""
    FREE = "free"
    PRO = "pro"
    ENTERPRISE = "enterprise"


class TaskStatus(str, Enum):
    """Status of a task."""
    PENDING = "pending"
    PLANNING = "planning"
    EXECUTING = "executing"
    AWAITING_TOOL = "awaiting_tool"
    COMPLETED = "completed"
    FAILED = "failed"
    CANCELLED = "cancelled"


class MessageRole(str, Enum):
    """Role of a message sender."""
    USER = "user"
    ASSISTANT = "assistant"
    SYSTEM = "system"


# ============================================
# LICENSE & DEVICE MODELS
# ============================================

class License(BaseModel):
    """License/subscription record."""
    id: UUID
    license_key: str
    plan: PlanType = PlanType.FREE
    max_devices: int = 1
    expires_at: Optional[datetime] = None
    created_at: datetime

    class Config:
        from_attributes = True


class Device(BaseModel):
    """Registered device."""
    id: UUID
    license_id: UUID
    revit_id: str
    machine_id: str
    device_name: Optional[str] = None
    last_seen_at: datetime
    created_at: datetime

    class Config:
        from_attributes = True


class ActiveSession(BaseModel):
    """Active session preventing concurrent usage."""
    id: UUID
    device_id: UUID
    license_id: UUID
    session_token: str
    started_at: datetime
    last_heartbeat: datetime
    expires_at: datetime

    class Config:
        from_attributes = True


# ============================================
# CHAT MODELS
# ============================================

class Conversation(BaseModel):
    """Chat conversation/session."""
    id: UUID
    device_id: UUID  # Firebase auth user ID
    title: str = "New Chat"
    created_at: datetime
    updated_at: datetime

    class Config:
        from_attributes = True


class Message(BaseModel):
    """Chat message."""
    id: UUID
    conversation_id: UUID
    role: MessageRole
    content: str
    tokens_used: int = 0
    task_id: Optional[UUID] = None
    created_at: datetime

    class Config:
        from_attributes = True


class Task(BaseModel):
    """Agent task execution record."""
    id: UUID
    conversation_id: UUID
    user_message: str
    status: TaskStatus = TaskStatus.PENDING
    result: Optional[str] = None
    error: Optional[str] = None
    created_at: datetime
    completed_at: Optional[datetime] = None

    class Config:
        from_attributes = True


class ConversationCreate(BaseModel):
    """Create a new conversation."""
    title: Optional[str] = "New Chat"


class MessageCreate(BaseModel):
    """Create a new message."""
    role: MessageRole
    content: str


class TaskCreate(BaseModel):
    """Create a new task."""
    user_message: str


class TaskResponse(BaseModel):
    """Task status response."""
    id: UUID
    status: TaskStatus
    result: Optional[str] = None
    error: Optional[str] = None
    has_pending_tool_calls: bool = False
    created_at: datetime
    completed_at: Optional[datetime] = None


class ConversationWithMessages(BaseModel):
    """Conversation with its messages."""
    id: UUID
    device_id: UUID
    title: str
    created_at: datetime
    updated_at: datetime
    messages: List[Message] = []

    class Config:
        from_attributes = True
