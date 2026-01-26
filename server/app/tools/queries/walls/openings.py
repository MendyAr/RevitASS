"""
Wall openings tools - Analyzing doors, windows, and voids in walls
"""

WALL_OPENINGS_TOOLS = [
    {
        "name": "getWallOpenings",
        "description": "Gets openings in ONE SPECIFIC wall (by ID). Use ONLY when user provides a specific wall ID. For questions about openings in ALL walls or multiple walls, use 'analyzeWallOpenings' instead - it's much more efficient. This function returns doors, windows, and geometric voids in a single wall.",
        "parameters": {
            "type": "object",
            "properties": {
                "wallId": {
                    "type": "string",
                    "description": "Wall element ID as string"
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Include detailed information about each opening including dimensions and position (default true)",
                    "default": True
                }
            },
            "required": ["wallId"]
        }
    },
    {
        "name": "analyzeWallOpenings",
        "description": "Comprehensive analysis of ALL openings in walls: doors, windows, AND generic rectangular wall openings (חורים/פתחים מלבניים). Detects any cut or void in walls. Shows which walls have openings, which don't, and statistics. MUST USE THIS when user asks about openings in walls (e.g., 'יש פתחים בקירות?', 'האם יש פתחים', 'analyze wall openings', 'which walls have doors?', 'האם יש חורים בקירות', 'נתח פתחים בקירות', 'אילו קירות יש להם דלתות')",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "EXTRACT from user query if they mention a level/floor/story in any language. Pass exactly as mentioned (e.g., 'Level 2', '3', 'קומה 3'). Omit if no level mentioned."
                },
                "wallFunction": {
                    "type": "string",
                    "description": "Optional wall function filter: 'architectural' for partitions, 'structural' for load-bearing/concrete walls",
                    "enum": ["architectural", "structural"]
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Include detailed information about each wall including opening density and positions (default true)",
                    "default": True
                }
            },
            "required": []
        }
    },
    {
        "name": "getOpeningsByType",
        "description": "Gets all openings of a specific type (doors or windows) in the project with filtering options. Groups by type, shows hosted vs orphaned openings, and provides statistics. Use when user asks about all doors or all windows (e.g., 'show all doors', 'list windows', 'כל הדלתות', 'חלונות בפרויקט', 'דלתות בקומה 2')",
        "parameters": {
            "type": "object",
            "properties": {
                "openingType": {
                    "type": "string",
                    "description": "Type of opening: 'door' or 'window' (also supports Hebrew: 'דלת' or 'חלון')",
                    "enum": ["door", "doors", "window", "windows", "דלת", "דלתות", "חלון", "חלונות"]
                },
                "levelName": {
                    "type": "string",
                    "description": "EXTRACT from user query if they mention a level/floor/story in any language. Pass exactly as mentioned (e.g., 'Level 2', '3', 'קומה 3'). Omit if no level mentioned."
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Include detailed information about each opening and its host wall (default true)",
                    "default": True
                },
                "limit": {
                    "type": "integer",
                    "description": "Maximum number of results to return (default 50)",
                    "default": 50
                }
            },
            "required": ["openingType"]
        }
    },
    {
        "name": "getOpeningLocations",
        "description": "Gets XYZ coordinates (center points) of openings (holes/voids) in walls for placing doors/windows at exact locations. Returns the center position of each geometric opening/void/cut in walls. MUST USE THIS when user wants to place doors or windows where openings already exist, or needs exact coordinates of holes in walls (e.g., 'put doors where the openings are', 'place doors at the hole locations', 'שים דלתות במקום הפתחים', 'תמקם דלתות בחורים')",
        "parameters": {
            "type": "object",
            "properties": {
                "wallId": {
                    "type": "string",
                    "description": "Optional: specific wall ID to get openings from. If not provided, returns openings from all walls."
                },
                "levelName": {
                    "type": "string",
                    "description": "EXTRACT from user query if they mention a level/floor/story in any language. Pass exactly as mentioned (e.g., 'Level 2', '3', 'קומה 3'). Omit if no level mentioned."
                }
            },
            "required": []
        }
    }
]
