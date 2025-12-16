"""
Creation command tools - Creating new elements in Revit
"""
from .walls import WALL_CREATION_TOOLS
from .openings import OPENING_CREATION_TOOLS
from .floors import FLOOR_CREATION_TOOLS
from .structural import STRUCTURAL_CREATION_TOOLS
from .infrastructure import INFRASTRUCTURE_CREATION_TOOLS
from .rooms import ROOM_CREATION_TOOLS
from .sheets import SHEET_CREATION_TOOLS

CREATION_COMMAND_TOOLS = (
    WALL_CREATION_TOOLS +
    OPENING_CREATION_TOOLS +
    FLOOR_CREATION_TOOLS +
    STRUCTURAL_CREATION_TOOLS +
    INFRASTRUCTURE_CREATION_TOOLS +
    ROOM_CREATION_TOOLS +
    SHEET_CREATION_TOOLS
)

__all__ = ["CREATION_COMMAND_TOOLS"]
