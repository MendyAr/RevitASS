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
                    "description": "Optional level name to limit search (e.g., 'Level 1')"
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
