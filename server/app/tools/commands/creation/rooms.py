"""
Room creation tools
"""

ROOM_CREATION_TOOLS = [
    {
        "name": "createRoom",
        "description": "Creates a room tag at a specific location. Use when user asks to create/add/tag a room. The room will automatically detect its boundaries from surrounding walls.",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "Level name where room will be created"
                },
                "x": {
                    "type": "number",
                    "description": "X coordinate in mm (point inside the desired room space)"
                },
                "y": {
                    "type": "number",
                    "description": "Y coordinate in mm (point inside the desired room space)"
                },
                "roomName": {
                    "type": "string",
                    "description": "Optional room name (e.g., 'Living Room', 'Kitchen')"
                },
                "roomNumber": {
                    "type": "string",
                    "description": "Optional room number (e.g., '101', 'A-01')"
                }
            },
            "required": ["levelName", "x", "y"]
        }
    }
]
