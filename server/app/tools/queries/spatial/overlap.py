"""
Overlap detection tools - Finding overlapping/duplicate elements
"""

OVERLAP_TOOLS = [
    {
        "name": "findOverlappingElements",
        "description": "Finds overlapping/duplicate elements at same location AND LEVEL. Returns: DUPLICATE (same level, delete one), OVERLAP (close, review), STACKED (different levels, normal). Columns at same XY on different floors are STACKED, not duplicates. Use for 'כפולים'/'חופפים' in Hebrew.",
        "parameters": {
            "type": "object",
            "properties": {
                "categoryName": {
                    "type": "string",
                    "description": "Category to check for overlaps. Supported: 'Columns' (עמודים), 'Walls' (קירות), 'Beams' (קורות), 'Floors' (רצפות), 'All' (check all categories)",
                    "enum": ["Columns", "Walls", "Beams", "Floors", "All"]
                },
                "levelName": {
                    "type": "string",
                    "description": "EXTRACT from user query if they mention a level/floor/story in any language. Pass exactly as mentioned (e.g., 'Level 2', '3', 'קומה 3'). Omit if no level mentioned."
                },
                "tolerance": {
                    "type": "number",
                    "description": "Distance tolerance in mm for considering elements as overlapping (default 10mm)",
                    "default": 10
                }
            },
            "required": ["categoryName"]
        }
    }
]
