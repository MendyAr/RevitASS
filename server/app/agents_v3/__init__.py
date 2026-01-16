"""
Structor V3: Single LLM with Pinecone Vector Search

Simple architecture:
1. User query → Embed with Gemini (QUESTION_ANSWERING)
2. Search Pinecone → Top 30 tools
3. Single Gemini LLM with function calling
4. Tool proxy → Revit client
5. Save to Data Connect
"""

# Lazy imports to avoid config loading at package import time
def get_structor_llm():
    from .llm import get_structor_llm as _get
    return _get()

def get_tool_selector():
    from .tool_selector import get_tool_selector as _get
    return _get()

# Direct class imports for type hints (only loaded when accessed)
def __getattr__(name):
    if name == "StructorLLM":
        from .llm import StructorLLM
        return StructorLLM
    if name == "ToolSelector":
        from .tool_selector import ToolSelector
        return ToolSelector
    if name == "ConversationManager":
        from .conversation import ConversationManager
        return ConversationManager
    raise AttributeError(f"module {__name__!r} has no attribute {name!r}")

__all__ = [
    "StructorLLM",
    "get_structor_llm",
    "ToolSelector",
    "get_tool_selector",
    "ConversationManager"
]
