"""
Query tools - Read-only operations on Revit project
Organized into logical modules for maintainability.
"""

# Import from modular structure
from .elements import ELEMENT_QUERY_TOOLS
from .listing import LISTING_QUERY_TOOLS
from .walls import WALL_QUERY_TOOLS
from .floors import FLOOR_QUERY_TOOLS
from .beams import BEAM_QUERY_TOOLS
from .spatial import SPATIAL_QUERY_TOOLS
from .context import CONTEXT_QUERY_TOOLS
from .views import VIEW_QUERY_TOOLS

# Combined list of all query tools for registration with Gemini
QUERY_TOOLS = (
    ELEMENT_QUERY_TOOLS +
    LISTING_QUERY_TOOLS +
    WALL_QUERY_TOOLS +
    FLOOR_QUERY_TOOLS +
    BEAM_QUERY_TOOLS +
    SPATIAL_QUERY_TOOLS +
    CONTEXT_QUERY_TOOLS +
    VIEW_QUERY_TOOLS
)

__all__ = [
    'QUERY_TOOLS',
    'ELEMENT_QUERY_TOOLS',
    'LISTING_QUERY_TOOLS',
    'WALL_QUERY_TOOLS',
    'FLOOR_QUERY_TOOLS',
    'BEAM_QUERY_TOOLS',
    'SPATIAL_QUERY_TOOLS',
    'CONTEXT_QUERY_TOOLS',
    'VIEW_QUERY_TOOLS'
]
