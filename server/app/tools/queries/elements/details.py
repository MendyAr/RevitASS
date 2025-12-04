"""
Element details tools - Getting detailed information about specific elements
"""

ELEMENT_DETAILS_TOOLS = [
    {
        "name": "getElementDetails",
        "description": "Gets detailed information about a specific element by its ID. Use when you need detailed info about a specific element",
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
