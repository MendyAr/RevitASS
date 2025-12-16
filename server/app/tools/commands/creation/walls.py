"""
Wall creation tools
"""

WALL_CREATION_TOOLS = [
    {
        "name": "createWall",
        "description": """Creates a SINGLE wall. For multiple walls (perimeter), call multiple times with user confirmation.

Modes:
1. Grid-to-grid: gridStart + gridEnd (wall between parallel grids)
2. Point-to-point: startPoint + endPoint (grid intersections like 'A1', 'B3')
3. Multi-level: baseLevelName + topLevelName (wall spanning floors)

Grid intersection: 'A1' = Grid A ∩ Grid 1. For perimeter walls, query grids first to plan.""",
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
