"""
Floor and ceiling creation tools
"""

FLOOR_CREATION_TOOLS = [
    {
        "name": "createFloor",
        "description": "Creates a floor slab with given boundary points. Use when user asks to create a floor/slab",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "Level name where floor will be created"
                },
                "boundaryPoints": {
                    "type": "string",
                    "description": "Boundary points as string in format 'x1,y1;x2,y2;x3,y3' (coordinates in mm). Must form a closed loop."
                },
                "floorType": {
                    "type": "string",
                    "description": "Optional floor type name"
                }
            },
            "required": ["levelName", "boundaryPoints"]
        }
    },
    {
        "name": "createCeiling",
        "description": "Creates a ceiling with given boundary points. Use when user asks to create a ceiling.",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "Level name where ceiling will be created"
                },
                "boundaryPoints": {
                    "type": "string",
                    "description": "Boundary points as string in format 'x1,y1;x2,y2;x3,y3' (coordinates in mm)"
                },
                "ceilingType": {
                    "type": "string",
                    "description": "Optional ceiling type name"
                },
                "heightOffset": {
                    "type": "number",
                    "description": "Height offset from level in mm (default 2700)"
                }
            },
            "required": ["levelName", "boundaryPoints"]
        }
    }
]
