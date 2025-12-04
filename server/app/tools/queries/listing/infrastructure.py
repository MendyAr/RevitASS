"""
Infrastructure listing tools - Listing grids and levels
"""

INFRASTRUCTURE_LISTING_TOOLS = [
    {
        "name": "listAllGrids",
        "description": "Lists all grid lines available in the project. Use when user asks what grids exist or wants to see all grids",
        "parameters": {
            "type": "object",
            "properties": {}
        }
    },
    {
        "name": "listAllLevels",
        "description": "Lists all levels in the project with their elevations. Use when user asks about levels, floors, or wants to know what levels exist in the project.",
        "parameters": {
            "type": "object",
            "properties": {}
        }
    }
]
