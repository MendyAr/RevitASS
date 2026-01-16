"""
Memory services module for Gemini 3 context management.

Provides:
- MemoryRetriever: 3-tier context retrieval (hot/warm/cold)
- ContextBuilder: Token-budgeted context assembly for Gemini
- EntityExtractor: Revit element ID extraction and caching
- Summarizer: Incremental conversation summarization
- PreferenceLearner: User preference learning
- ModelSelector: Dynamic Flash/Pro model selection
"""

from .models import (
    ConversationContext,
    EntityContext,
    UserPreferences,
    BuiltContext,
    Entity,
    EntityType,
)
from .memory_retriever import MemoryRetriever, get_memory_retriever
from .context_builder import ContextBuilder
from .entity_extractor import EntityExtractor
from .summarizer import ConversationSummarizer
from .preference_learner import PreferenceLearner
from .model_selector import ModelSelector

__all__ = [
    # Models
    "ConversationContext",
    "EntityContext",
    "UserPreferences",
    "BuiltContext",
    "Entity",
    "EntityType",
    # Services
    "MemoryRetriever",
    "get_memory_retriever",
    "ContextBuilder",
    "EntityExtractor",
    "ConversationSummarizer",
    "PreferenceLearner",
    "ModelSelector",
]
