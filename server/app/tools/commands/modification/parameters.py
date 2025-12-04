"""
Parameter modification tools
"""

PARAMETER_MODIFICATION_TOOLS = [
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
    }
]
