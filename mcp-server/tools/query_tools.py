"""
Query tools - Read-only operations on Revit project
"""

QUERY_TOOLS = [
    {
        "name": "findElementsBetweenGrids",
        "description": "Searches for elements located between two grid lines in the Revit project. Use this when the user asks about elements between specific grids (e.g., 'between E2 and E3', 'wall between grid A and B')",
        "parameters": {
            "type": "object",
            "properties": {
                "gridName1": {
                    "type": "string",
                    "description": "First grid name (e.g., 'E2', 'A', '1')"
                },
                "gridName2": {
                    "type": "string",
                    "description": "Second grid name (e.g., 'E3', 'B', '2')"
                },
                "levelName": {
                    "type": "string",
                    "description": "Optional level name to filter results (e.g., 'Level 1', 'L1')"
                },
                "categoryName": {
                    "type": "string",
                    "description": "Optional category name to filter (e.g., 'Walls', 'Structural Framing', 'Doors')"
                }
            },
            "required": ["gridName1", "gridName2"]
        }
    },
    {
        "name": "findElementsByCategory",
        "description": "Finds all elements of a specific category in the project. Use this when user asks about all elements of a type (e.g., 'all walls', 'show me doors', 'list columns')",
        "parameters": {
            "type": "object",
            "properties": {
                "categoryName": {
                    "type": "string",
                    "description": "Category name (e.g., 'Walls', 'Doors', 'Windows', 'Structural Columns', 'Floors')"
                },
                "levelName": {
                    "type": "string",
                    "description": "Optional level name to filter (e.g., 'Level 1', 'L1')"
                },
                "limit": {
                    "type": "integer",
                    "description": "Maximum number of results to return (default 50)",
                    "default": 50
                }
            },
            "required": ["categoryName"]
        }
    },
    {
        "name": "findElementsByLevel",
        "description": "Finds all elements on a specific level. Use when user asks about a specific level (e.g., 'what's on level 1?', 'show elements at L2')",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "Level name (e.g., 'Level 1', 'L1', 'Ground Floor')"
                },
                "categoryName": {
                    "type": "string",
                    "description": "Optional category to filter by"
                },
                "limit": {
                    "type": "integer",
                    "description": "Maximum number of results (default 50)",
                    "default": 50
                }
            },
            "required": ["levelName"]
        }
    },
    {
        "name": "getElementDetails",
        "description": "Gets detailed information about a specific element by its ID. Use when you need detailed info about a specific element",
        "parameters": {
            "type": "object",
            "properties": {
                "elementId": {
                    "type": "string",
                    "description": "Element ID as string"
                }
            },
            "required": ["elementId"]
        }
    },
    {
        "name": "listAllGrids",
        "description": "Lists all grid lines available in the project. Use when user asks what grids exist or wants to see all grids",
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
        "name": "getProjectStatistics",
        "description": "Gets overall statistics about the Revit project including counts of major element categories (walls, doors, windows, rooms, floors, columns, etc.). Use when user asks for a summary or overview of the project, or asks 'how many' without specifying a category.",
        "parameters": {
            "type": "object",
            "properties": {
                "includeByLevel": {
                    "type": "boolean",
                    "description": "Whether to include breakdown by level (default false for faster response)",
                    "default": False
                }
            }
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
    }
]
