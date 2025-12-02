"""
Element query tools - Finding and retrieving specific elements
"""

ELEMENT_QUERY_TOOLS = [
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
                    "description": "Optional level name to filter results (e.g., 'Level 1', 'L1')"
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
                    "description": "Optional level name to filter (e.g., 'Level 1', 'L1')"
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
    },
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
    },
    {
        "name": "findElementsByDimensions",
        "description": "Finds structural elements by their cross-section dimensions or sizes. Use when user asks about element sizes, section dimensions, or filters like 'beams smaller than 20cm height', 'columns with width 40cm', 'walls thicker than 20cm', 'floors thinner than 15cm'. Supports Hebrew: קורות/עמודים/קירות/רצפות עם חתך/עובי קטן/גדול מ...",
        "parameters": {
            "type": "object",
            "properties": {
                "categoryName": {
                    "type": "string",
                    "description": "Category to search: 'Beams' (קורות), 'Columns' (עמודים), 'Walls' (קירות), 'Floors' (רצפות)",
                    "enum": ["Beams", "Columns", "Walls", "Floors"]
                },
                "minHeight": {
                    "type": "number",
                    "description": "Minimum height/depth in cm. For beams/columns: section height. For walls: height. For floors: thickness."
                },
                "maxHeight": {
                    "type": "number",
                    "description": "Maximum height/depth in cm"
                },
                "minWidth": {
                    "type": "number",
                    "description": "Minimum width in cm. For beams/columns: section width. For walls: thickness."
                },
                "maxWidth": {
                    "type": "number",
                    "description": "Maximum width in cm"
                },
                "levelName": {
                    "type": "string",
                    "description": "Optional level name to filter (e.g., 'Level 1')"
                },
                "listElements": {
                    "type": "boolean",
                    "description": "Whether to list individual elements with their IDs (default true)",
                    "default": True
                }
            },
            "required": ["categoryName"]
        }
    }
]
