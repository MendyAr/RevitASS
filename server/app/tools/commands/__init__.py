"""
Command tools - Write operations on Revit project (create, modify, delete, view)
Organized into logical modules for maintainability.
"""

# Import from modular structure
from .creation import CREATION_COMMAND_TOOLS
from .modification import MODIFICATION_COMMAND_TOOLS
from .deletion import DELETION_COMMAND_TOOLS
from .view import VIEW_COMMAND_TOOLS

# Combined list of all command tools for registration with Gemini
COMMAND_TOOLS = CREATION_COMMAND_TOOLS + MODIFICATION_COMMAND_TOOLS + DELETION_COMMAND_TOOLS + VIEW_COMMAND_TOOLS

__all__ = [
    'COMMAND_TOOLS',
    'CREATION_COMMAND_TOOLS',
    'MODIFICATION_COMMAND_TOOLS',
    'DELETION_COMMAND_TOOLS',
    'VIEW_COMMAND_TOOLS'
]
