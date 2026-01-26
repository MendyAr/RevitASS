"""
Element finder tools - Finding elements by location, category, or level
"""

ELEMENT_FINDER_TOOLS = [
    {
        "name": "findElementsBetweenGrids",
        "description": "Searches for elements located between two grid lines in the Revit project. Use this when the user asks about elements between specific grids (e.g., 'between E2 and E3', 'wall between grid A and B')",
        "parameters": {
            "type": "object",
            "properties": {
                "gridName1": {
                    "type": "string",
                    "description": "First grid name (e.g., 'E2', 'A', '1')"
                },
                "gridName2": {
                    "type": "string",
                    "description": "Second grid name (e.g., 'E3', 'B', '2')"
                },
                "levelName": {
                    "type": "string",
                    "description": "EXTRACT from user query if they mention a level/floor/story in any language. Pass exactly as mentioned (e.g., 'Level 2', '3', 'קומה 3'). Omit if no level mentioned."
                },
                "categoryName": {
                    "type": "string",
                    "description": "Optional category name to filter (e.g., 'Walls', 'Structural Framing', 'Doors')"
                }
            },
            "required": ["gridName1", "gridName2"]
        }
    },
    {
        "name": "findElementsByCategory",
        "description": "Finds all elements of a specific category in the project. Use this when user asks about all elements of a type (e.g., 'all walls', 'show me doors', 'list columns')",
        "parameters": {
            "type": "object",
            "properties": {
                "categoryName": {
                    "type": "string",
                    "description": "Category name (e.g., 'Walls', 'Doors', 'Windows', 'Structural Columns', 'Floors')"
                },
                "levelName": {
                    "type": "string",
                    "description": "EXTRACT from user query if they mention a level/floor/story in any language. Pass exactly as mentioned (e.g., 'Level 2', '3', 'קומה 3'). Omit if no level mentioned."
                },
                "limit": {
                    "type": "integer",
                    "description": "Maximum number of results to return (default 50)",
                    "default": 50
                }
            },
            "required": ["categoryName"]
        }
    },
    {
        "name": "findElementsByLevel",
        "description": "Finds all elements on a specific level. Use when user asks about a specific level (e.g., 'what's on level 1?', 'show elements at L2')",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "Level name (e.g., 'Level 1', 'L1', 'Ground Floor')"
                },
                "categoryName": {
                    "type": "string",
                    "description": "Optional category to filter by"
                },
                "limit": {
                    "type": "integer",
                    "description": "Maximum number of results (default 50)",
                    "default": 50
                }
            },
            "required": ["levelName"]
        }
    }
]
