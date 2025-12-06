"""
Deletion command tools - Removing elements from Revit
"""
from .single import SINGLE_DELETION_TOOLS
from .bulk import BULK_DELETION_TOOLS
from .openings import OPENING_DELETION_TOOLS

DELETION_COMMAND_TOOLS = SINGLE_DELETION_TOOLS + BULK_DELETION_TOOLS + OPENING_DELETION_TOOLS

__all__ = ["DELETION_COMMAND_TOOLS"]
