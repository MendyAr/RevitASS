"""
Infrastructure creation tools - Grids and levels
"""

INFRASTRUCTURE_CREATION_TOOLS = [
    {
        "name": "createGrid",
        "description": "Creates a new grid line. Use when user asks to add a grid.",
        "parameters": {
            "type": "object",
            "properties": {
                "gridName": {
                    "type": "string",
                    "description": "Name for the new grid (e.g., 'A', '1', 'E2')"
                },
                "startX": {
                    "type": "number",
                    "description": "Start point X coordinate in mm"
                },
                "startY": {
                    "type": "number",
                    "description": "Start point Y coordinate in mm"
                },
                "endX": {
                    "type": "number",
                    "description": "End point X coordinate in mm"
                },
                "endY": {
                    "type": "number",
                    "description": "End point Y coordinate in mm"
                }
            },
            "required": ["gridName", "startX", "startY", "endX", "endY"]
        }
    },
    {
        "name": "createLevel",
        "description": "Creates a new level at specified elevation. Use when user asks to add a level/floor.",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "Name for the new level (e.g., 'Level 3', 'Roof')"
                },
                "elevation": {
                    "type": "number",
                    "description": "Elevation in mm from project base (e.g., 6000 for 6 meters)"
                }
            },
            "required": ["levelName", "elevation"]
        }
    }
]
