"""
Floor slope tools - Detecting and analyzing sloped/raked floors
"""

FLOOR_SLOPE_TOOLS = [
    {
        "name": "analyzeSlopedFloors",
        "description": "Detects and analyzes sloped floors (רצפות משופעות / מפלס בשיפוע) - floors that are NOT at a uniform/flat level. Use when user asks about sloped floors, floors with slope, non-flat floors, ramps, or in Hebrew: 'האם יש מפלס בשיפוע?', 'רצפות משופעות', 'שיפוע ברצפה', 'רצפה לא שטוחה', 'רמפה'. Detects slopes via: SlabShapeEditor vertices, geometry analysis of top face normal, boundary curve Z variations, and SpanDirection parameter.",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "EXTRACT from user query if they mention a level/floor/story in any language. Pass exactly as mentioned (e.g., 'Level 2', '3', 'קומה 3'). Omit if no level mentioned."
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Include detailed slope information: angle, percentage, direction, elevation range (default true)",
                    "default": True
                },
                "maxResults": {
                    "type": "integer",
                    "description": "Maximum number of sloped floors to return (default 100)",
                    "default": 100
                }
            },
            "required": []
        }
    }
]
