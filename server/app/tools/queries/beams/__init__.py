"""
Beam query tools - Analysis and detection of beam properties
"""

from .slopes import BEAM_SLOPE_TOOLS

# Combined list of all beam query tools
BEAM_QUERY_TOOLS = (
    BEAM_SLOPE_TOOLS
)

__all__ = [
    'BEAM_QUERY_TOOLS',
    'BEAM_SLOPE_TOOLS'
]
