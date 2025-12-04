"""
Structural element creation tools - Columns and beams
"""

STRUCTURAL_CREATION_TOOLS = [
    {
        "name": "createColumn",
        "description": "Creates a structural column at grid intersection. Use when user asks to create/add a column at a specific location.",
        "parameters": {
            "type": "object",
            "properties": {
                "gridX": {
                    "type": "string",
                    "description": "X-axis grid name (e.g., 'A', 'B', '1')"
                },
                "gridY": {
                    "type": "string",
                    "description": "Y-axis grid name (e.g., '1', '2', 'A')"
                },
                "baseLevelName": {
                    "type": "string",
                    "description": "Base level name (e.g., 'Level 1')"
                },
                "topLevelName": {
                    "type": "string",
                    "description": "Top level name (e.g., 'Level 2')"
                },
                "columnType": {
                    "type": "string",
                    "description": "Optional column type/family name"
                }
            },
            "required": ["gridX", "gridY", "baseLevelName", "topLevelName"]
        }
    },
    {
        "name": "createBeam",
        "description": "Creates a structural beam between two grid intersections. Use when user asks to create/add a beam.",
        "parameters": {
            "type": "object",
            "properties": {
                "startGridX": {
                    "type": "string",
                    "description": "Starting X-axis grid name"
                },
                "startGridY": {
                    "type": "string",
                    "description": "Starting Y-axis grid name"
                },
                "endGridX": {
                    "type": "string",
                    "description": "Ending X-axis grid name"
                },
                "endGridY": {
                    "type": "string",
                    "description": "Ending Y-axis grid name"
                },
                "levelName": {
                    "type": "string",
                    "description": "Level name for the beam"
                },
                "beamType": {
                    "type": "string",
                    "description": "Optional beam type/family name"
                }
            },
            "required": ["startGridX", "startGridY", "endGridX", "endGridY", "levelName"]
        }
    }
]
