"""
Command tools - Write operations on Revit project (create, modify, delete)
Organized into logical modules for maintainability.
"""

from .creation_commands import CREATION_COMMAND_TOOLS
from .modification_commands import MODIFICATION_COMMAND_TOOLS
from .deletion_commands import DELETION_COMMAND_TOOLS

# Combined list of all command tools for registration with Gemini
COMMAND_TOOLS = CREATION_COMMAND_TOOLS + MODIFICATION_COMMAND_TOOLS + DELETION_COMMAND_TOOLS

__all__ = [
    'COMMAND_TOOLS',
    'CREATION_COMMAND_TOOLS',
    'MODIFICATION_COMMAND_TOOLS',
    'DELETION_COMMAND_TOOLS'
]
