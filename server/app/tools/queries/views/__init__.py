"""
View query tools - Read-only operations for listing and inspecting views
"""
from .listing import VIEW_LISTING_TOOLS
from .details import VIEW_DETAILS_TOOLS

VIEW_QUERY_TOOLS = VIEW_LISTING_TOOLS + VIEW_DETAILS_TOOLS

__all__ = ["VIEW_QUERY_TOOLS", "VIEW_LISTING_TOOLS", "VIEW_DETAILS_TOOLS"]
