"""
Transform tools - Moving, rotating, and splitting elements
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
    },
    {
        "name": "splitMultiLoopFloor",
        "description": "Splits a multi-loop floor into separate floor elements. Each separate boundary loop becomes its own floor element, while nested loops remain as holes. Use when user asks to split a multi-loop floor or separate floor regions.",
        "parameters": {
            "type": "object",
            "properties": {
                "floorId": {
                    "type": "string",
                    "description": "Floor element ID to split"
                }
            },
            "required": ["floorId"]
        }
    }
]
