"""
Conversation history management with Data Connect persistence.

Handles:
- In-memory conversation history for Gemini
- Thought signature preservation (required for Gemini 3 function calling)
- Serialization/deserialization for Data Connect storage
"""
import json
import logging
from typing import List, Dict, Any, Optional
from datetime import datetime

from google.genai import types

logger = logging.getLogger(__name__)


class ConversationManager:
    """
    Manages conversation history for a session.

    Preserves thought signatures and function call/response structure
    as required by Gemini 3 for multi-turn function calling.
    """

    def __init__(self, session_id: str):
        self.session_id = session_id
        self.history: List[types.Content] = []
        self._loaded = False

    def add_user_message(self, message: str) -> None:
        """Add a user message to history."""
        self.history.append(types.Content(
            role="user",
            parts=[types.Part(text=message)]
        ))

    def add_model_response(self, content: types.Content) -> None:
        """
        Add model response to history.

        IMPORTANT: Preserves thought signatures and all parts as-is.
        Do not modify or filter parts - Gemini requires exact preservation.
        """
        self.history.append(content)

    def add_function_responses(
        self,
        responses: List[tuple[str, Dict[str, Any]]]
    ) -> None:
        """
        Add function responses to history.

        Args:
            responses: List of (function_name, result_dict) tuples
        """
        parts = [
            types.Part.from_function_response(name=name, response=result)
            for name, result in responses
        ]
        self.history.append(types.Content(role="user", parts=parts))

    def get_history(self) -> List[types.Content]:
        """Get conversation history for Gemini."""
        return self.history

    def clear(self) -> None:
        """Clear conversation history."""
        self.history = []

    async def load_from_dataconnect(self, user_id: str) -> bool:
        """
        Load conversation history from Data Connect.

        Args:
            user_id: Firebase user ID for repository access

        Returns:
            True if history was loaded, False if no existing conversation
        """
        if self._loaded:
            return True

        try:
            from server.app.db import get_repository

            repo = get_repository(user_id)
            # Try to get conversation by session_id
            conversation = repo.get_conversation_by_session(self.session_id)

            if conversation and conversation.messages:
                self.history = deserialize_history(conversation.messages)
                self._loaded = True
                logger.info(f"Loaded {len(self.history)} history items for session {self.session_id}")
                return True

        except Exception as e:
            logger.warning(f"Failed to load conversation history: {e}")

        self._loaded = True  # Mark as loaded even if empty
        return False

    async def save_to_dataconnect(
        self,
        user_id: str,
        final_response: str
    ) -> bool:
        """
        Save conversation history to Data Connect.

        Args:
            user_id: Firebase user ID
            final_response: The final text response from the model

        Returns:
            True if saved successfully
        """
        try:
            from server.app.db import get_repository

            repo = get_repository(user_id)
            serialized = serialize_history(self.history)

            repo.upsert_conversation(
                session_id=self.session_id,
                messages=serialized,
                last_response=final_response,
                updated_at=datetime.utcnow()
            )
            logger.info(f"Saved conversation for session {self.session_id}")
            return True

        except Exception as e:
            logger.error(f"Failed to save conversation: {e}")
            return False


def serialize_history(history: List[types.Content]) -> str:
    """
    Serialize conversation history to JSON for storage.

    Handles:
    - Text parts
    - Function call parts
    - Function response parts
    - Thought parts (with signatures)
    """
    serialized = []

    for content in history:
        parts_data = []
        for part in content.parts:
            part_dict = {}

            # Text part
            if hasattr(part, 'text') and part.text:
                part_dict['text'] = part.text
                # Preserve thought flag if present
                if hasattr(part, 'thought') and part.thought:
                    part_dict['thought'] = True

            # Function call part
            if hasattr(part, 'function_call') and part.function_call:
                part_dict['function_call'] = {
                    'name': part.function_call.name,
                    'args': dict(part.function_call.args) if part.function_call.args else {}
                }

            # Function response part
            if hasattr(part, 'function_response') and part.function_response:
                part_dict['function_response'] = {
                    'name': part.function_response.name,
                    'response': part.function_response.response
                }

            # Only add non-empty parts
            if part_dict:
                parts_data.append(part_dict)

        if parts_data:
            serialized.append({
                'role': content.role,
                'parts': parts_data
            })

    return json.dumps(serialized)


def deserialize_history(json_str: str) -> List[types.Content]:
    """
    Deserialize conversation history from JSON.

    Reconstructs types.Content objects with proper part types.
    """
    data = json.loads(json_str)
    history = []

    for content_data in data:
        parts = []
        for part_data in content_data.get('parts', []):

            # Text part
            if 'text' in part_data:
                part = types.Part(text=part_data['text'])
                # Note: thought flag is informational only on deserialization
                parts.append(part)

            # Function call part
            elif 'function_call' in part_data:
                fc = part_data['function_call']
                part = types.Part.from_function_call(
                    name=fc['name'],
                    args=fc.get('args', {})
                )
                parts.append(part)

            # Function response part
            elif 'function_response' in part_data:
                fr = part_data['function_response']
                part = types.Part.from_function_response(
                    name=fr['name'],
                    response=fr.get('response', {})
                )
                parts.append(part)

        if parts:
            history.append(types.Content(
                role=content_data['role'],
                parts=parts
            ))

    return history
