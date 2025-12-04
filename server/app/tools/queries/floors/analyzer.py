"""
Floor analyzer tools - Getting floor details by level
"""

FLOOR_ANALYZER_TOOLS = [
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
    }
]
