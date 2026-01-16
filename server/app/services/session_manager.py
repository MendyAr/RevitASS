"""
In-memory session management for conversation state
"""
from dataclasses import dataclass, field
from datetime import datetime, timedelta
from typing import Dict, List, Optional, Any
from uuid import uuid4
import asyncio
import logging

logger = logging.getLogger(__name__)


@dataclass
class ConversationMessage:
    """A single message in the conversation history"""
    role: str  # "user", "assistant", "function"
    content: Optional[str] = None
    function_name: Optional[str] = None
    function_args: Optional[Dict[str, Any]] = None
    function_result: Optional[str] = None
    timestamp: datetime = field(default_factory=datetime.utcnow)


@dataclass
class Session:
    """Represents a chat session with conversation state

    Note: Gemini conversation history is managed internally by the Chat API
    in GeminiClient, keyed by session_id. We only store high-level
    conversation history here for logging/debugging purposes.
    """
    session_id: str
    project_context: str
    preferred_language: str
    conversation_history: List[ConversationMessage] = field(default_factory=list)
    created_at: datetime = field(default_factory=datetime.utcnow)
    last_activity: datetime = field(default_factory=datetime.utcnow)
    pending_request_id: Optional[str] = None
    is_cancelled: bool = False
    # Database persistence fields
    device_id: Optional[str] = None  # Firebase user ID for DB persistence
    conversation_id: Optional[str] = None  # Firestore conversation ID


class SessionManager:
    """Manages chat sessions with TTL and LRU eviction"""

    def __init__(self, ttl_minutes: int = 60, max_sessions: int = 100):
        self._sessions: Dict[str, Session] = {}
        self._ttl = timedelta(minutes=ttl_minutes)
        self._max_sessions = max_sessions
        self._cleanup_task: Optional[asyncio.Task] = None

    async def start_cleanup_task(self):
        """Start background task for session cleanup"""
        self._cleanup_task = asyncio.create_task(self._cleanup_loop())
        logger.info("Session cleanup task started")

    async def stop_cleanup_task(self):
        """Stop the cleanup task"""
        if self._cleanup_task:
            self._cleanup_task.cancel()
            try:
                await self._cleanup_task
            except asyncio.CancelledError:
                pass
            logger.info("Session cleanup task stopped")

    async def _cleanup_loop(self):
        """Background loop to clean up expired sessions"""
        while True:
            await asyncio.sleep(300)  # Every 5 minutes
            self._cleanup_expired()

    def _cleanup_expired(self):
        """Remove expired sessions"""
        now = datetime.utcnow()
        expired = [
            sid for sid, session in self._sessions.items()
            if now - session.last_activity > self._ttl
        ]
        for sid in expired:
            del self._sessions[sid]
            logger.info(f"Session {sid} expired and removed")

        if expired:
            logger.info(f"Cleaned up {len(expired)} expired sessions")

    def create_session(
        self,
        project_context: str,
        language: str,
        device_id: Optional[str] = None,
        conversation_id: Optional[str] = None
    ) -> Session:
        """Create a new session, optionally linked to a device and conversation."""
        # Enforce max sessions with LRU eviction
        if len(self._sessions) >= self._max_sessions:
            self._cleanup_expired()
            if len(self._sessions) >= self._max_sessions:
                # Remove oldest session (LRU)
                oldest = min(self._sessions.values(), key=lambda s: s.last_activity)
                del self._sessions[oldest.session_id]
                logger.info(f"Evicted oldest session {oldest.session_id} (LRU)")

        session = Session(
            session_id=str(uuid4()),
            project_context=project_context,
            preferred_language=language,
            device_id=device_id,
            conversation_id=conversation_id
        )
        self._sessions[session.session_id] = session
        logger.info(f"Created session {session.session_id}")
        return session

    def get_session(self, session_id: str) -> Optional[Session]:
        """Get a session by ID, updating last_activity"""
        session = self._sessions.get(session_id)
        if session:
            session.last_activity = datetime.utcnow()
        return session

    def delete_session(self, session_id: str) -> bool:
        """Delete a session"""
        if session_id in self._sessions:
            del self._sessions[session_id]
            logger.info(f"Deleted session {session_id}")
            return True
        return False

    def add_message(self, session_id: str, message: ConversationMessage):
        """Add a message to session history"""
        session = self.get_session(session_id)
        if session:
            session.conversation_history.append(message)

    def set_pending_request(self, session_id: str, request_id: str):
        """Set the pending request ID for a session"""
        session = self.get_session(session_id)
        if session:
            session.pending_request_id = request_id
            session.is_cancelled = False

    def cancel_request(self, session_id: str, request_id: str) -> bool:
        """Cancel a pending request"""
        session = self.get_session(session_id)
        if session and session.pending_request_id == request_id:
            session.is_cancelled = True
            return True
        return False

    def is_cancelled(self, session_id: str) -> bool:
        """Check if the current request is cancelled"""
        session = self.get_session(session_id)
        return session.is_cancelled if session else False

    def get_session_count(self) -> int:
        """Get current number of active sessions"""
        return len(self._sessions)
