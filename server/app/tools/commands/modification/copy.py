"""
Copy tools - Copying and duplicating elements
"""

COPY_TOOLS = [
    {
        "name": "copyElement",
        "description": "Copies an element with an offset. Use when user asks to copy/duplicate an element.",
        "parameters": {
            "type": "object",
            "properties": {
                "elementId": {
                    "type": "string",
                    "description": "Element ID to copy"
                },
                "deltaX": {
                    "type": "number",
                    "description": "Offset in X direction (mm)"
                },
                "deltaY": {
                    "type": "number",
                    "description": "Offset in Y direction (mm)"
                },
                "deltaZ": {
                    "type": "number",
                    "description": "Offset in Z direction (mm)"
                }
            },
            "required": ["elementId", "deltaX", "deltaY", "deltaZ"]
        }
    },
    {
        "name": "copyElementToLevel",
        "description": "Copies an element to another level. Use when user asks to copy an element to a different floor/level.",
        "parameters": {
            "type": "object",
            "properties": {
                "elementId": {
                    "type": "string",
                    "description": "Element ID to copy"
                },
                "targetLevelName": {
                    "type": "string",
                    "description": "Target level name (e.g., 'Level 2')"
                }
            },
            "required": ["elementId", "targetLevelName"]
        }
    }
]
