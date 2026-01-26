"""
Volume calculation tools - Calculating element volumes
"""

VOLUME_TOOLS = [
    {
        "name": "calculateElementVolume",
        "description": "Calculates the total volume of elements by category (columns, floors, walls, beams/structural framing). Use when user asks about volume (נפח), material quantity, concrete volume, or cubic meters of elements. Supports filtering by level. Returns volume in cubic meters (m³).",
        "parameters": {
            "type": "object",
            "properties": {
                "categoryName": {
                    "type": "string",
                    "description": "Category of elements to calculate volume for. Supported: 'Columns'/'Structural Columns' (עמודים), 'Floors' (רצפות), 'Walls' (קירות), 'Beams'/'Structural Framing' (קורות)",
                    "enum": ["Columns", "Structural Columns", "Floors", "Walls", "Beams", "Structural Framing"]
                },
                "levelName": {
                    "type": "string",
                    "description": "EXTRACT from user query if they mention a level/floor/story in any language. Pass exactly as mentioned (e.g., 'Level 2', '3', 'קומה 3'). Omit if no level mentioned."
                },
                "wallFunction": {
                    "type": "string",
                    "description": "For walls only: filter by function type - 'architectural' for partitions, 'structural' for load-bearing/concrete walls, 'all' for both",
                    "enum": ["architectural", "structural", "all"]
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Whether to include breakdown by element type (default true)",
                    "default": True
                }
            },
            "required": ["categoryName"]
        }
    }
]
