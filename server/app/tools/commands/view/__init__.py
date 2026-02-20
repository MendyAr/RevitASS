"""
View command tools - View manipulation operations including:
- Visibility: hide, show, isolate, reset
- Creation: floor plans, sections, elevations, 3D views, callouts
- Management: switch, rename, delete, templates, scale, detail level
- Graphics: V/G category and element overrides
"""
from .visibility import VIEW_VISIBILITY_TOOLS
from .creation import VIEW_CREATION_TOOLS
from .management import VIEW_MANAGEMENT_TOOLS
from .graphics import VIEW_GRAPHICS_TOOLS

VIEW_COMMAND_TOOLS = (
    VIEW_VISIBILITY_TOOLS +
    VIEW_CREATION_TOOLS +
    VIEW_MANAGEMENT_TOOLS +
    VIEW_GRAPHICS_TOOLS
)

__all__ = [
    "VIEW_COMMAND_TOOLS",
    "VIEW_VISIBILITY_TOOLS",
    "VIEW_CREATION_TOOLS",
    "VIEW_MANAGEMENT_TOOLS",
    "VIEW_GRAPHICS_TOOLS"
]
