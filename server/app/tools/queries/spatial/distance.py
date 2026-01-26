"""
Distance measurement tools - Measuring distances between elements
"""

DISTANCE_TOOLS = [
    {
        "name": "measureDistanceBetweenElements",
        "description": "Measures the horizontal (axial) distance between two elements, from center to center. Use when user asks about distance between elements, spacing between columns, distance between walls, or 'מרחק בין' in Hebrew. Returns distance in meters. Can measure between specific element IDs or find nearest/farthest pairs in a category.",
        "parameters": {
            "type": "object",
            "properties": {
                "elementId1": {
                    "type": "string",
                    "description": "First element ID. If not provided, will analyze all elements in the category."
                },
                "elementId2": {
                    "type": "string",
                    "description": "Second element ID. If not provided, will analyze all elements in the category."
                },
                "categoryName": {
                    "type": "string",
                    "description": "Category to analyze if element IDs not provided: 'Columns' (עמודים), 'Walls' (קירות), 'Beams' (קורות)",
                    "enum": ["Columns", "Walls", "Beams"]
                },
                "levelName": {
                    "type": "string",
                    "description": "EXTRACT from user query if they mention a level/floor/story in any language. Pass exactly as mentioned (e.g., 'Level 2', '3', 'קומה 3'). Omit if no level mentioned."
                },
                "analysisType": {
                    "type": "string",
                    "description": "Type of analysis when no specific IDs provided: 'nearest' finds closest pairs, 'farthest' finds most distant pairs, 'all' shows distance matrix, 'statistics' shows min/max/average",
                    "enum": ["nearest", "farthest", "all", "statistics"],
                    "default": "statistics"
                },
                "maxResults": {
                    "type": "integer",
                    "description": "Maximum number of distance pairs to return (default 10)",
                    "default": 10
                }
            }
        }
    }
]
