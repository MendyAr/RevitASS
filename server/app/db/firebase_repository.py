"""
Firebase Repository for Firestore CRUD operations.

All operations are scoped to a Firebase Auth user ID.
Uses async Firestore client for non-blocking operations.
"""
import logging
from datetime import datetime, timezone
from typing import List, Optional
from uuid import UUID, uuid4
from google.cloud.firestore import AsyncClient, FieldFilter
from google.cloud import firestore

from ..firebase_config import get_firestore_client
from .models import (
    Conversation, Message, Task, MessageRole, TaskStatus,
    ConversationWithMessages
)

logger = logging.getLogger(__name__)


def _to_uuid(s: str) -> UUID:
    """Convert string to UUID, handling Firestore document IDs."""
    try:
        return UUID(s)
    except ValueError:
        # Generate deterministic UUID from string for non-UUID IDs
        import hashlib
        hash_bytes = hashlib.md5(s.encode()).digest()
        return UUID(bytes=hash_bytes)


def _now() -> datetime:
    """Get current UTC datetime."""
    return datetime.now(timezone.utc)


class FirebaseRepository:
    """
    Repository for Firestore operations scoped to a user.

    Firestore Schema:
    - users/{userId}/conversations/{conversationId}
    - users/{userId}/conversations/{conversationId}/messages/{messageId}
    - tasks/{taskId}  (top-level for real-time queries)
    """

    def __init__(self, user_id: str):
        """
        Initialize repository for a specific Firebase Auth user.

        Args:
            user_id: Firebase Auth UID
        """
        self.user_id = user_id
        self._db: Optional[AsyncClient] = None

    @property
    def db(self) -> AsyncClient:
        """Lazy-load Firestore client."""
        if self._db is None:
            self._db = get_firestore_client()
        return self._db

    def _user_ref(self):
        """Get reference to user document."""
        return self.db.collection('users').document(self.user_id)

    def _conversations_ref(self):
        """Get reference to user's conversations collection."""
        return self._user_ref().collection('conversations')

    def _conversation_ref(self, conversation_id: str):
        """Get reference to specific conversation."""
        return self._conversations_ref().document(conversation_id)

    def _messages_ref(self, conversation_id: str):
        """Get reference to conversation's messages collection."""
        return self._conversation_ref(conversation_id).collection('messages')

    # ==================== User Setup ====================

    async def ensure_user_exists(self) -> None:
        """
        Ensure user document exists in Firestore.
        Creates the user document if it doesn't exist.
        """
        user_ref = self._user_ref()
        doc = await user_ref.get()

        if not doc.exists:
            await user_ref.set({
                'created_at': _now(),
                'updated_at': _now(),
            })
            logger.info(f"Created user document for {self.user_id}")

    # ==================== Conversations ====================

    async def create_conversation(self, title: str = "New Chat") -> Conversation:
        """Create a new conversation for this user."""
        await self.ensure_user_exists()

        now = _now()
        conv_ref = self._conversations_ref().document()

        data = {
            'title': title,
            'created_at': now,
            'updated_at': now,
            'message_count': 0,
        }
        await conv_ref.set(data)

        logger.debug(f"Created conversation {conv_ref.id} for user {self.user_id}")

        return Conversation(
            id=_to_uuid(conv_ref.id),
            device_id=_to_uuid(self.user_id),
            title=title,
            created_at=now,
            updated_at=now,
        )

    async def get_conversation(self, conversation_id: str) -> Optional[Conversation]:
        """Get a conversation by ID."""
        conv_ref = self._conversation_ref(conversation_id)
        doc = await conv_ref.get()

        if not doc.exists:
            return None

        data = doc.to_dict()
        return Conversation(
            id=_to_uuid(doc.id),
            device_id=_to_uuid(self.user_id),
            title=data.get('title', 'Untitled'),
            created_at=data.get('created_at', _now()),
            updated_at=data.get('updated_at', _now()),
        )

    async def get_conversations(self, limit: int = 50) -> List[Conversation]:
        """Get all conversations for this user, ordered by most recent."""
        query = self._conversations_ref()\
            .order_by('updated_at', direction=firestore.Query.DESCENDING)\
            .limit(limit)

        docs = await query.get()

        return [
            Conversation(
                id=_to_uuid(doc.id),
                device_id=_to_uuid(self.user_id),
                title=doc.to_dict().get('title', 'Untitled'),
                created_at=doc.to_dict().get('created_at', _now()),
                updated_at=doc.to_dict().get('updated_at', _now()),
            )
            for doc in docs
        ]

    async def update_conversation_title(self, conversation_id: str, title: str) -> bool:
        """Update a conversation's title."""
        conv_ref = self._conversation_ref(conversation_id)

        doc = await conv_ref.get()
        if not doc.exists:
            return False

        await conv_ref.update({
            'title': title,
            'updated_at': _now(),
        })
        return True

    async def delete_conversation(self, conversation_id: str) -> bool:
        """Delete a conversation and all its messages."""
        conv_ref = self._conversation_ref(conversation_id)

        doc = await conv_ref.get()
        if not doc.exists:
            return False

        # Delete all messages in subcollection first
        messages_ref = self._messages_ref(conversation_id)
        async for msg_doc in messages_ref.stream():
            await msg_doc.reference.delete()

        # Delete associated tasks
        tasks_query = self.db.collection('tasks')\
            .where(filter=FieldFilter('conversation_id', '==', conversation_id))\
            .where(filter=FieldFilter('user_id', '==', self.user_id))

        async for task_doc in tasks_query.stream():
            await task_doc.reference.delete()

        # Delete conversation
        await conv_ref.delete()

        logger.info(f"Deleted conversation {conversation_id} for user {self.user_id}")
        return True

    # ==================== Messages ====================

    async def create_message(
        self,
        conversation_id: str,
        role: MessageRole,
        content: str,
        task_id: Optional[str] = None,
        tokens_used: int = 0
    ) -> Message:
        """Create a new message in a conversation."""
        # Verify conversation exists
        conv = await self.get_conversation(conversation_id)
        if not conv:
            raise ValueError("Conversation not found or access denied")

        now = _now()
        msg_ref = self._messages_ref(conversation_id).document()

        data = {
            'role': role.value,
            'content': content,
            'tokens_used': tokens_used,
            'task_id': task_id,
            'created_at': now,
        }
        await msg_ref.set(data)

        # Update conversation's updated_at and message_count
        conv_ref = self._conversation_ref(conversation_id)
        await conv_ref.update({
            'updated_at': now,
            'message_count': firestore.Increment(1),
        })

        return Message(
            id=_to_uuid(msg_ref.id),
            conversation_id=_to_uuid(conversation_id),
            role=role,
            content=content,
            tokens_used=tokens_used,
            task_id=_to_uuid(task_id) if task_id else None,
            created_at=now,
        )

    async def get_messages(
        self,
        conversation_id: str,
        limit: int = 100,
    ) -> List[Message]:
        """Get messages from a conversation, ordered by creation time."""
        # Verify conversation exists
        conv = await self.get_conversation(conversation_id)
        if not conv:
            return []

        query = self._messages_ref(conversation_id)\
            .order_by('created_at', direction=firestore.Query.ASCENDING)\
            .limit(limit)

        docs = await query.get()

        return [
            Message(
                id=_to_uuid(doc.id),
                conversation_id=_to_uuid(conversation_id),
                role=MessageRole(doc.to_dict().get('role', 'user')),
                content=doc.to_dict().get('content', ''),
                tokens_used=doc.to_dict().get('tokens_used', 0),
                task_id=_to_uuid(doc.to_dict()['task_id']) if doc.to_dict().get('task_id') else None,
                created_at=doc.to_dict().get('created_at', _now()),
            )
            for doc in docs
        ]

    async def get_conversation_with_messages(
        self,
        conversation_id: str,
        message_limit: int = 100
    ) -> Optional[ConversationWithMessages]:
        """Get a conversation with its messages."""
        conv = await self.get_conversation(conversation_id)
        if not conv:
            return None

        messages = await self.get_messages(conversation_id, limit=message_limit)

        return ConversationWithMessages(
            id=conv.id,
            device_id=conv.device_id,
            title=conv.title,
            created_at=conv.created_at,
            updated_at=conv.updated_at,
            messages=messages
        )

    # ==================== Tasks ====================

    async def create_task(self, conversation_id: str, user_message: str) -> Task:
        """Create a new task (top-level collection for real-time)."""
        # Verify conversation exists
        conv = await self.get_conversation(conversation_id)
        if not conv:
            raise ValueError("Conversation not found or access denied")

        now = _now()
        task_ref = self.db.collection('tasks').document()

        data = {
            'conversation_id': conversation_id,
            'user_id': self.user_id,
            'user_message': user_message,
            'status': TaskStatus.PENDING.value,
            'result': None,
            'error': None,
            'created_at': now,
            'completed_at': None,
        }
        await task_ref.set(data)

        logger.debug(f"Created task {task_ref.id} for conversation {conversation_id}")

        return Task(
            id=_to_uuid(task_ref.id),
            conversation_id=_to_uuid(conversation_id),
            user_message=user_message,
            status=TaskStatus.PENDING,
            result=None,
            error=None,
            created_at=now,
            completed_at=None,
        )

    async def get_task(self, task_id: str) -> Optional[Task]:
        """Get a task by ID (verifies user ownership)."""
        task_ref = self.db.collection('tasks').document(task_id)
        doc = await task_ref.get()

        if not doc.exists:
            return None

        data = doc.to_dict()

        # Verify ownership
        if data.get('user_id') != self.user_id:
            return None

        return Task(
            id=_to_uuid(doc.id),
            conversation_id=_to_uuid(data.get('conversation_id', '')),
            user_message=data.get('user_message', ''),
            status=TaskStatus(data.get('status', 'pending')),
            result=data.get('result'),
            error=data.get('error'),
            created_at=data.get('created_at', _now()),
            completed_at=data.get('completed_at'),
        )

    async def update_task_status(
        self,
        task_id: str,
        status: TaskStatus,
        result_text: Optional[str] = None,
        error: Optional[str] = None
    ) -> bool:
        """Update a task's status."""
        # Verify ownership
        task = await self.get_task(task_id)
        if not task:
            return False

        task_ref = self.db.collection('tasks').document(task_id)

        updates = {'status': status.value}

        if result_text is not None:
            updates['result'] = result_text
        if error is not None:
            updates['error'] = error
        if status in (TaskStatus.COMPLETED, TaskStatus.FAILED, TaskStatus.CANCELLED):
            updates['completed_at'] = _now()

        await task_ref.update(updates)
        return True

    async def get_active_tasks(self, conversation_id: str) -> List[Task]:
        """Get active (non-completed) tasks for a conversation."""
        conv = await self.get_conversation(conversation_id)
        if not conv:
            return []

        # Query tasks not in terminal states
        terminal_states = [TaskStatus.COMPLETED.value, TaskStatus.FAILED.value, TaskStatus.CANCELLED.value]

        query = self.db.collection('tasks')\
            .where(filter=FieldFilter('conversation_id', '==', conversation_id))\
            .where(filter=FieldFilter('user_id', '==', self.user_id))\
            .order_by('created_at', direction=firestore.Query.DESCENDING)

        docs = await query.get()

        # Filter out terminal states (can't use NOT IN with Firestore)
        return [
            Task(
                id=_to_uuid(doc.id),
                conversation_id=_to_uuid(doc.to_dict().get('conversation_id', '')),
                user_message=doc.to_dict().get('user_message', ''),
                status=TaskStatus(doc.to_dict().get('status', 'pending')),
                result=doc.to_dict().get('result'),
                error=doc.to_dict().get('error'),
                created_at=doc.to_dict().get('created_at', _now()),
                completed_at=doc.to_dict().get('completed_at'),
            )
            for doc in docs
            if doc.to_dict().get('status') not in terminal_states
        ]

    # ==================== Feedback ====================

    async def create_feedback(
        self,
        conversation_id: str,
        message_content: str,
        rating: str,
        context_messages: List[dict],
        comment: Optional[str] = None
    ) -> str:
        """
        Create a feedback document in Firestore.

        Args:
            conversation_id: The conversation ID
            message_content: The AI message being rated
            rating: 'positive' or 'negative'
            context_messages: Last 10 messages for context
            comment: Optional user comment

        Returns:
            The feedback document ID
        """
        now = _now()
        feedback_ref = self.db.collection('feedback').document()

        data = {
            'user_id': self.user_id,
            'conversation_id': conversation_id,
            'message_content': message_content,
            'rating': rating,
            'comment': comment,
            'context_messages': context_messages,
            'created_at': now,
        }
        await feedback_ref.set(data)

        logger.info(f"Created feedback {feedback_ref.id} for conversation {conversation_id}")

        return feedback_ref.id


def get_firebase_repository(user_id: str) -> FirebaseRepository:
    """Factory function to create a repository for a Firebase user."""
    return FirebaseRepository(user_id)
