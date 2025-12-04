"""
Single element deletion tools
"""

SINGLE_DELETION_TOOLS = [
    {
        "name": "deleteElement",
        "description": "Deletes an element from the project. Use when user asks to delete/remove an element",
        "parameters": {
            "type": "object",
            "properties": {
                "elementId": {
                    "type": "string",
                    "description": "Element ID as string"
                }
            },
            "required": ["elementId"]
        }
    }
]
