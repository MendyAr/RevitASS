"""
Element dimensions tools - Finding elements by their physical dimensions
"""

ELEMENT_DIMENSIONS_TOOLS = [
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
                    "description": "EXTRACT from user query if they mention a level/floor/story in any language. Pass exactly as mentioned (e.g., 'Level 2', '3', 'קומה 3'). Omit if no level mentioned."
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
