"""
Deletion command tools - Removing elements from Revit
"""

DELETION_COMMAND_TOOLS = [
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
    },
    {
        "name": "deleteElementsByFilter",
        "description": "Deletes multiple elements by filter criteria (category and/or level). Use when user asks to delete all elements of a type on a level (e.g., 'delete all walls on level 2', 'remove all doors from level 1', 'מחק את כל הקירות במפלס 2'). IMPORTANT: This is a destructive operation - always use dryRun=true first to show count, then confirm with user before actual deletion.",
        "parameters": {
            "type": "object",
            "properties": {
                "categoryName": {
                    "type": "string",
                    "description": "Category of elements to delete (e.g., 'Walls', 'Doors', 'Windows', 'Floors', 'Structural Columns')"
                },
                "levelName": {
                    "type": "string",
                    "description": "Level name to filter elements (e.g., 'Level 1', 'קומה 2')"
                },
                "wallFunction": {
                    "type": "string",
                    "description": "For walls only: filter by function type - 'architectural' for partitions, 'structural' for load-bearing walls, or 'all' for both",
                    "enum": ["architectural", "structural", "all"]
                },
                "dryRun": {
                    "type": "boolean",
                    "description": "If true, only returns count of elements that would be deleted without actually deleting them. Use this first to confirm with user before actual deletion.",
                    "default": True
                }
            },
            "required": ["categoryName"]
        }
    },
    {
        "name": "deleteElementsBetweenGrids",
        "description": "Deletes elements located between two grid lines. Use when user asks to delete elements between specific grids (e.g., 'delete walls between grid A and B'). IMPORTANT: Always use dryRun=true first.",
        "parameters": {
            "type": "object",
            "properties": {
                "gridName1": {
                    "type": "string",
                    "description": "First grid name"
                },
                "gridName2": {
                    "type": "string",
                    "description": "Second grid name"
                },
                "categoryName": {
                    "type": "string",
                    "description": "Category of elements to delete (e.g., 'Walls', 'Doors')"
                },
                "levelName": {
                    "type": "string",
                    "description": "Optional level name to filter"
                },
                "dryRun": {
                    "type": "boolean",
                    "description": "If true, only returns count without deleting. Always use true first!",
                    "default": True
                }
            },
            "required": ["gridName1", "gridName2", "categoryName"]
        }
    }
]
