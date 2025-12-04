"""
Floor openings tools - Detecting and analyzing openings in floors
"""

FLOOR_OPENINGS_TOOLS = [
    {
        "name": "analyzeFloorOpenings",
        "description": "Detects and analyzes ALL openings in floors including: rectangular floor openings (voids cut into slabs), shaft openings that pass through floors, MEP penetrations, and any geometric voids. Use when user asks about floor openings, holes in floors, voids in slabs, shaft openings, or in Hebrew: 'האם יש פתחים ברצפה?', 'רצפה עם פתחים', 'חורים ברצפה', 'פתחי שאפט', 'פתחים בלוחות', 'ניתוח פתחים ברצפות'. Returns opening dimensions, area, type classification, and location.",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "Optional level name to filter floors (e.g., 'Level 1', 'Ground Floor')"
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Include detailed information about each opening including dimensions, area, and location (default true)",
                    "default": True
                },
                "maxResults": {
                    "type": "integer",
                    "description": "Maximum number of floors to return in results (default 100)",
                    "default": 100
                }
            },
            "required": []
        }
    },
    {
        "name": "getFloorOpenings",
        "description": "Gets detailed information about openings in ONE SPECIFIC floor (by ID). Use ONLY when user provides a specific floor ID. For questions about openings in ALL floors or multiple floors, use 'analyzeFloorOpenings' instead. Returns all opening types: rectangular openings, shaft openings, MEP penetrations, and geometric voids with dimensions and locations.",
        "parameters": {
            "type": "object",
            "properties": {
                "floorId": {
                    "type": "string",
                    "description": "Floor element ID as string"
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Include detailed information about each opening (default true)",
                    "default": True
                }
            },
            "required": ["floorId"]
        }
    }
]
