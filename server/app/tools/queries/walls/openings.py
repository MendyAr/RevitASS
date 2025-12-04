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
                    "description": "Optional level name to filter walls (e.g., 'Level 1', 'L01', 'קומה 2')"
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
                    "description": "Optional level name to filter results (e.g., 'Level 1', 'קומה 3')"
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
    }
]
