"""
Modification command tools - Modifying existing elements in Revit
"""

MODIFICATION_COMMAND_TOOLS = [
    {
        "name": "modifyElementParameter",
        "description": "Modifies a parameter of an existing element. Use when user asks to change/update/modify an element property",
        "parameters": {
            "type": "object",
            "properties": {
                "elementId": {
                    "type": "string",
                    "description": "Element ID as string"
                },
                "parameterName": {
                    "type": "string",
                    "description": "Parameter name to modify (e.g., 'Height', 'Width', 'Comments', 'Mark')"
                },
                "newValue": {
                    "type": "string",
                    "description": "New value for the parameter"
                }
            },
            "required": ["elementId", "parameterName", "newValue"]
        }
    },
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
