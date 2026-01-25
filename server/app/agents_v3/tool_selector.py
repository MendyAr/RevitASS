"""
Tool selector using Pinecone vector search.

Embeds user query with Gemini (QUESTION_ANSWERING task type)
and searches Pinecone for most relevant tools.
"""
import logging
from typing import List, Dict, Any, Optional

from google import genai
from google.genai import types

from ..tools import ALL_TOOLS
from .pinecone.client import get_pinecone_client, EMBEDDING_DIMENSION

logger = logging.getLogger(__name__)

# Cache tool declarations by name for fast lookup
_TOOL_BY_NAME: Dict[str, Dict[str, Any]] = {tool["name"]: tool for tool in ALL_TOOLS}


class ToolSelector:
    """
    Selects relevant tools for a user query using Pinecone vector search.

    Flow:
    1. Embed user query with Gemini (QUESTION_ANSWERING)
    2. Search Pinecone for top K similar tool embeddings
    3. Return full tool declarations for those tools
    """

    def __init__(self):
        self._gemini = genai.Client()
        self._pinecone = None  # Lazy init

    @property
    def pinecone(self):
        """Lazy-load Pinecone client."""
        if self._pinecone is None:
            self._pinecone = get_pinecone_client()
        return self._pinecone

    async def select(
        self,
        query: str,
        top_k: int = 30,
        filter_type: Optional[str] = None,
        history: Optional[List[str]] = None
    ) -> List[Dict[str, Any]]:
        """
        Select top K tools most relevant to the user query.

        Args:
            query: User's natural language query
            top_k: Number of tools to return (default 30)
            filter_type: Optional filter by type ("query" or "command")
            history: Optional list of recent message strings for context-aware selection

        Returns:
            List of tool declarations (dicts with name, description, parameters)
        """
        # Build context-aware query by including recent conversation history
        # This prevents topic jumping by keeping previous context in tool selection
        context_query = query
        if history:
            # Include last 5 messages for context (truncated to avoid token limits)
            context_parts = []
            for msg in history[-5:]:
                # Truncate long messages and clean up
                truncated = msg[:200].strip()
                if truncated:
                    context_parts.append(truncated)
            if context_parts:
                # Prepend context with separator
                context_query = " | ".join(context_parts) + " | " + query
                logger.debug(f"Context-aware query: {context_query[:100]}...")

        # Embed the query with QUESTION_ANSWERING task type
        # (optimized for chatbox queries)
        result = self._gemini.models.embed_content(
            model="gemini-embedding-001",
            contents=context_query,
            config=types.EmbedContentConfig(
                task_type="QUESTION_ANSWERING",
                output_dimensionality=EMBEDDING_DIMENSION
            )
        )
        query_embedding = result.embeddings[0].values

        # Search Pinecone
        matches = self.pinecone.query(
            vector=query_embedding,
            top_k=top_k,
            include_metadata=True
        )

        # Extract tool names and optionally filter by type
        tool_names = []
        for match in matches:
            tool_name = match["id"]
            metadata = match.get("metadata", {})

            # Apply type filter if specified
            if filter_type and metadata.get("type") != filter_type:
                continue

            tool_names.append(tool_name)

        # Get full tool declarations
        tools = []
        for name in tool_names:
            if name in _TOOL_BY_NAME:
                tools.append(_TOOL_BY_NAME[name])
            else:
                logger.warning(f"Tool '{name}' found in Pinecone but not in registry")

        logger.info(f"Selected {len(tools)} tools for query: '{query[:50]}...'")
        return tools

    async def select_with_scores(
        self,
        query: str,
        top_k: int = 30
    ) -> List[Dict[str, Any]]:
        """
        Select tools with similarity scores (for debugging/analysis).

        Returns:
            List of dicts with 'tool', 'score', and 'metadata'
        """
        result = self._gemini.models.embed_content(
            model="gemini-embedding-001",
            contents=query,
            config=types.EmbedContentConfig(
                task_type="QUESTION_ANSWERING",
                output_dimensionality=EMBEDDING_DIMENSION
            )
        )
        query_embedding = result.embeddings[0].values

        matches = self.pinecone.query(
            vector=query_embedding,
            top_k=top_k,
            include_metadata=True
        )

        results = []
        for match in matches:
            tool_name = match["id"]
            if tool_name in _TOOL_BY_NAME:
                results.append({
                    "tool": _TOOL_BY_NAME[tool_name],
                    "score": match["score"],
                    "metadata": match.get("metadata", {})
                })

        return results


# Global selector instance
_tool_selector: Optional[ToolSelector] = None


def get_tool_selector() -> ToolSelector:
    """Get or create the global tool selector."""
    global _tool_selector
    if _tool_selector is None:
        _tool_selector = ToolSelector()
    return _tool_selector


async def select_top_tools(
    query: str,
    k: int = 30,
    history: Optional[List[str]] = None
) -> List[Dict[str, Any]]:
    """
    Convenience function to select top K tools for a query.

    Args:
        query: User's natural language query
        k: Number of tools to return (default 30)
        history: Optional conversation history for context-aware selection

    This is the main entry point for tool selection.
    """
    selector = get_tool_selector()
    return await selector.select(query, top_k=k, history=history)
