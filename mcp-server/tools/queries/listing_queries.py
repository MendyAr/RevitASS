"""
Listing query tools - Listing available elements, types, grids, and levels
"""

LISTING_QUERY_TOOLS = [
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
    },
    {
        "name": "listAllWallTypes",
        "description": "Lists all wall types available in the project. Use when user asks about available wall types or wants to see what wall types exist.",
        "parameters": {
            "type": "object",
            "properties": {}
        }
    },
    {
        "name": "listAllDoorTypes",
        "description": "Lists all door types (families) available in the project. Use when user asks about available door types.",
        "parameters": {
            "type": "object",
            "properties": {}
        }
    },
    {
        "name": "listAllWindowTypes",
        "description": "Lists all window types (families) available in the project. Use when user asks about available window types.",
        "parameters": {
            "type": "object",
            "properties": {}
        }
    },
    {
        "name": "getFloorsByLevel",
        "description": "Gets detailed information about all floors on a specific level, including area, type, and whether each is a single floor or a complex multi-region floor. Use when user asks about floor area, floor details, or floor counts on a level (e.g., 'what is the floor area on level 3?', 'how many floors on level 1?', 'show me floor details')",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "Level name (e.g., 'Level 1', 'קומה 3', 'Ground Floor')"
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Whether to include detailed info about each floor (default true)",
                    "default": True
                }
            },
            "required": ["levelName"]
        }
    },
    {
        "name": "getWallsByType",
        "description": "Gets walls filtered by wall function type (architectural or structural). ALWAYS use this function when user asks specifically about 'architectural walls' (קירות אדריכליים) or 'structural walls' (קירות בטון/קונסטרוקטיביים). This provides accurate counts separated by wall function, not just category.",
        "parameters": {
            "type": "object",
            "properties": {
                "wallFunction": {
                    "type": "string",
                    "description": "Wall function type: 'architectural' for non-structural walls (partitions, curtain walls), 'structural' for load-bearing concrete/masonry walls, or 'all' for both with breakdown",
                    "enum": ["architectural", "structural", "all"]
                },
                "levelName": {
                    "type": "string",
                    "description": "Optional level name to filter walls by level"
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Whether to include detailed breakdown by wall type (default true)",
                    "default": True
                }
            },
            "required": ["wallFunction"]
        }
    }
]
