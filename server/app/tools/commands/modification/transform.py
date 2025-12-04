"""
Transform tools - Moving and rotating elements
"""

TRANSFORM_TOOLS = [
    {
        "name": "moveElement",
        "description": "Moves an element to a new location. Use when user asks to move/relocate an element",
        "parameters": {
            "type": "object",
            "properties": {
                "elementId": {
                    "type": "string",
                    "description": "Element ID as string"
                },
                "deltaX": {
                    "type": "number",
                    "description": "Move distance in X direction (mm)"
                },
                "deltaY": {
                    "type": "number",
                    "description": "Move distance in Y direction (mm)"
                },
                "deltaZ": {
                    "type": "number",
                    "description": "Move distance in Z direction (mm)"
                }
            },
            "required": ["elementId", "deltaX", "deltaY", "deltaZ"]
        }
    },
    {
        "name": "rotateElement",
        "description": "Rotates an element by a specified angle. Use when user asks to rotate an element.",
        "parameters": {
            "type": "object",
            "properties": {
                "elementId": {
                    "type": "string",
                    "description": "Element ID to rotate"
                },
                "angle": {
                    "type": "number",
                    "description": "Rotation angle in degrees (positive = counter-clockwise)"
                }
            },
            "required": ["elementId", "angle"]
        }
    }
]
