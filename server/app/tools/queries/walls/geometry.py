"""
Wall geometry query tools - Get wall positions as grid intersections
"""

WALL_GEOMETRY_TOOLS = [
    {
        "name": "getWallsWithGeometry",
        "description": "Gets walls with their START and END positions as grid intersections (e.g., 'A1' to 'A5'). Use this to understand wall layout before copying patterns to another level. If levelName is not provided, returns walls from ALL levels grouped by level. Returns wall ID, positions, length, type, and level.",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "Optional: Level name to query walls from (e.g., 'Level 2'). If not specified, returns walls from all levels."
                },
                "wallFunction": {
                    "type": "string",
                    "description": "Optional: 'structural', 'architectural', or 'all' (default: 'all')",
                    "enum": ["structural", "architectural", "all"]
                }
            },
            "required": []
        }
    }
]
