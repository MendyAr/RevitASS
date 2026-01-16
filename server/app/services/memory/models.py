"""
Data models for the memory system.

All models are Pydantic for validation and serialization.
"""

from datetime import datetime
from enum import Enum
from typing import List, Optional, Dict, Any
from pydantic import BaseModel, Field


class EntityType(str, Enum):
    """Types of Revit entities we track."""
    WALL = "wall"
    FLOOR = "floor"
    ROOM = "room"
    DOOR = "door"
    WINDOW = "window"
    COLUMN = "column"
    LEVEL = "level"
    GRID = "grid"
    ELEMENT = "element"  # Generic fallback


class Entity(BaseModel):
    """A cached Revit entity reference."""
    entity_type: EntityType
    revit_id: str  # Element ID in Revit
    display_name: str  # Human-readable name
    properties: Dict[str, Any] = Field(default_factory=dict)
    last_referenced: datetime = Field(default_factory=datetime.utcnow)
    reference_count: int = 1


class ToolCall(BaseModel):
    """A recorded tool call from conversation history."""
    name: str
    args: Dict[str, Any] = Field(default_factory=dict)
    result_summary: Optional[str] = None
    timestamp: datetime = Field(default_factory=datetime.utcnow)


class ConversationMessage(BaseModel):
    """A message with enhanced metadata for memory."""
    role: str  # "user", "assistant", "tool"
    content: str
    timestamp: datetime = Field(default_factory=datetime.utcnow)
    token_count: int = 0
    entities_mentioned: List[str] = Field(default_factory=list)
    tool_calls: List[ToolCall] = Field(default_factory=list)


class ConversationContext(BaseModel):
    """Context retrieved from conversation history."""
    conversation_id: str
    summary: Optional[str] = None  # Summary of older messages
    recent_messages: List[ConversationMessage] = Field(default_factory=list)
    total_message_count: int = 0
    last_activity: Optional[datetime] = None


class EntityContext(BaseModel):
    """Context of recently referenced Revit entities."""
    entities: List[Entity] = Field(default_factory=list)

    def to_prompt_text(self) -> str:
        """Format entities for prompt injection."""
        if not self.entities:
            return ""

        lines = ["Recently referenced elements:"]
        for e in self.entities[:10]:  # Limit to top 10
            props = ", ".join(f"{k}={v}" for k, v in list(e.properties.items())[:3])
            lines.append(f"- {e.display_name} (ID: {e.revit_id}, type: {e.entity_type.value})")
            if props:
                lines.append(f"  Properties: {props}")

        return "\n".join(lines)


class UserPreferences(BaseModel):
    """Learned user preferences."""
    language: str = "he"  # Default to Hebrew
    default_level: Optional[str] = None
    preferred_wall_types: List[str] = Field(default_factory=list)
    common_workflows: List[str] = Field(default_factory=list)
    response_style: str = "detailed"  # "detailed" or "concise"
    learned_at: Optional[datetime] = None

    def to_prompt_text(self) -> str:
        """Format preferences for prompt injection."""
        parts = [f"User language preference: {self.language}"]

        if self.default_level:
            parts.append(f"Default level: {self.default_level}")

        if self.preferred_wall_types:
            parts.append(f"Preferred wall types: {', '.join(self.preferred_wall_types[:3])}")

        if self.common_workflows:
            parts.append(f"Common operations: {', '.join(self.common_workflows[:3])}")

        if self.response_style:
            parts.append(f"Response style: {self.response_style}")

        return ". ".join(parts) + "."


class BuiltContext(BaseModel):
    """The final assembled context for Gemini."""
    system_prompt: str
    conversation_context: str
    entity_context: str
    preference_context: str
    document_context: Optional[str] = None
    total_tokens: int = 0
    model_selected: str = "gemini-2.5-flash"

    def to_full_context(self) -> str:
        """Combine all context parts into a single string."""
        parts = [self.system_prompt]

        if self.preference_context:
            parts.append(f"\n## User Preferences\n{self.preference_context}")

        if self.entity_context:
            parts.append(f"\n## Context\n{self.entity_context}")

        if self.conversation_context:
            parts.append(f"\n## Conversation History\n{self.conversation_context}")

        if self.document_context:
            parts.append(f"\n## Document\n{self.document_context}")

        return "\n".join(parts)


class SummarizationRequest(BaseModel):
    """Request to summarize a conversation segment."""
    conversation_id: str
    messages: List[ConversationMessage]
    existing_summary: Optional[str] = None


class SummarizationResult(BaseModel):
    """Result of conversation summarization."""
    summary: str
    message_count_summarized: int
    key_entities: List[str] = Field(default_factory=list)
    key_actions: List[str] = Field(default_factory=list)
