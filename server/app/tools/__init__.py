"""
Tool definitions for Gemini function calling

This module provides all tool definitions organized in a modular structure:
- queries/: Read-only operations (elements, listing, walls, floors, spatial, context)
- commands/: Write operations (creation, modification, deletion)
- registry.py: FunctionRegistry for function classification and metadata
"""
from .queries import QUERY_TOOLS
from .commands import COMMAND_TOOLS
from .registry import FunctionRegistry, FunctionType, FunctionMetadata

# Combined list of all tools
ALL_TOOLS = QUERY_TOOLS + COMMAND_TOOLS

__all__ = [
    "QUERY_TOOLS",
    "COMMAND_TOOLS",
    "ALL_TOOLS",
    "FunctionRegistry",
    "FunctionType",
    "FunctionMetadata"
]
