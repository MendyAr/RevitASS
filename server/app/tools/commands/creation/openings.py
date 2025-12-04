"""
Opening creation tools - Doors and windows
"""

OPENING_CREATION_TOOLS = [
    {
        "name": "createDoor",
        "description": "Creates a door in a wall. Use when user asks to add/create/insert a door in a wall",
        "parameters": {
            "type": "object",
            "properties": {
                "wallId": {
                    "type": "string",
                    "description": "Wall element ID where door will be placed"
                },
                "positionAlongWall": {
                    "type": "number",
                    "description": "Position along wall from start point in mm (e.g., 1500 for 1.5m from wall start)"
                },
                "levelName": {
                    "type": "string",
                    "description": "Level name (e.g., 'Level 1')"
                },
                "doorType": {
                    "type": "string",
                    "description": "Optional door type/family name"
                }
            },
            "required": ["wallId", "positionAlongWall", "levelName"]
        }
    },
    {
        "name": "createWindow",
        "description": "Creates a window in a wall. Use when user asks to add/create/insert a window in a wall",
        "parameters": {
            "type": "object",
            "properties": {
                "wallId": {
                    "type": "string",
                    "description": "Wall element ID where window will be placed"
                },
                "positionAlongWall": {
                    "type": "number",
                    "description": "Position along wall from start point in mm"
                },
                "sillHeight": {
                    "type": "number",
                    "description": "Window sill height from floor in mm (e.g., 900 for 90cm)"
                },
                "levelName": {
                    "type": "string",
                    "description": "Level name (e.g., 'Level 1')"
                },
                "windowType": {
                    "type": "string",
                    "description": "Optional window type/family name"
                }
            },
            "required": ["wallId", "positionAlongWall", "sillHeight", "levelName"]
        }
    }
]
