"""
Wall creation tools
"""

WALL_CREATION_TOOLS = [
    {
        "name": "createWall",
        "description": """Creates a wall. Supports THREE modes:
1. Between two parallel grids: gridStart='A', gridEnd='B' (wall from grid A to grid B)
2. Between two grid intersections (POINTS): startPoint='A1', endPoint='A3' (wall from point A1 to point A3, where A1 = Grid A ∩ Grid 1)
3. Multi-level: add baseLevelName + topLevelName for walls spanning floors

IMPORTANT: When user says 'point A1' or 'נקודה A1' or 'from A1 to B3', use startPoint/endPoint parameters!
Grid intersection notation: 'A1' = intersection of Grid A and Grid 1""",
        "parameters": {
            "type": "object",
            "properties": {
                "startPoint": {
                    "type": "string",
                    "description": "Start point as grid intersection (e.g., 'A1' = Grid A ∩ Grid 1, 'B3' = Grid B ∩ Grid 3). Use this when user specifies POINTS like 'from A1 to A3'"
                },
                "endPoint": {
                    "type": "string",
                    "description": "End point as grid intersection (e.g., 'A3', 'C2'). Use with startPoint for point-to-point walls"
                },
                "gridStart": {
                    "type": "string",
                    "description": "Starting grid name for grid-to-grid walls (e.g., 'A', 'B'). Use when creating wall between two parallel grids"
                },
                "gridEnd": {
                    "type": "string",
                    "description": "Ending grid name for grid-to-grid walls (e.g., 'B', 'C'). Use with gridStart"
                },
                "levelName": {
                    "type": "string",
                    "description": "Level name (e.g., 'Level 1', 'Level 2'). Use with height parameter"
                },
                "height": {
                    "type": "number",
                    "description": "Wall height in mm (e.g., 3000 for 3 meters). Use with levelName"
                },
                "baseLevelName": {
                    "type": "string",
                    "description": "Base level for multi-level wall (e.g., 'Level 1')"
                },
                "topLevelName": {
                    "type": "string",
                    "description": "Top level for multi-level wall (e.g., 'Level 2')"
                },
                "wallType": {
                    "type": "string",
                    "description": "Wall type name (optional). Use 'structural' or 'concrete' for structural walls"
                }
            },
            "required": []
        }
    }
]
