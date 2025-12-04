"""
Modification command tools - Modifying existing elements in Revit
"""
from .parameters import PARAMETER_MODIFICATION_TOOLS
from .transform import TRANSFORM_TOOLS
from .copy import COPY_TOOLS

MODIFICATION_COMMAND_TOOLS = (
    PARAMETER_MODIFICATION_TOOLS +
    TRANSFORM_TOOLS +
    COPY_TOOLS
)

__all__ = ["MODIFICATION_COMMAND_TOOLS"]
