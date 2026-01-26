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
                    "description": "EXTRACT from user query if they mention a level/floor/story in any language. Pass exactly as mentioned (e.g., 'Level 2', '3', 'קומה 3'). Omit if no level mentioned."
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
    },
    {
        "name": "findMultiLoopFloors",
        "description": """Finds floors with multiple SEPARATE boundary loops (רצפות מרובות לולאות נפרדות) - floors that were created as a single element but have two or more disconnected boundary loops in their sketch, creating multiple "islands" or regions within the same floor element.

DEFINITION: A multi-loop floor is when:
1. A floor is drawn as ONE element in Revit
2. The floor's boundary sketch contains TWO or more SEPARATE loops
3. These loops are NOT nested (not one inside another like an opening)
4. Each loop creates a separate floor region/"island"

This is DIFFERENT from:
- Floor with opening (one loop inside another - that's a hole/void)
- This tool finds floors where loops are SIDE BY SIDE, not nested

Use this tool when user asks about:
- רצפה מרובת לולאות / לולאות נפרדות
- Floor with multiple separate regions
- Floor with disconnected boundaries
- Floor creating multiple islands
- Split floor element / floor with gaps
- Floors that should be split into separate elements""",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "EXTRACT from user query if they mention a level/floor/story in any language. Pass exactly as mentioned (e.g., 'Level 2', '3', 'קומה 3'). Omit if no level mentioned."
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Include detailed information about each loop (default true)",
                    "default": True
                },
                "maxResults": {
                    "type": "integer",
                    "description": "Maximum number of results (default 50)",
                    "default": 50
                }
            },
            "required": []
        }
    },
    {
        "name": "findFloorElevationChanges",
        "description": """Finds elevation changes between floors on the SAME level (שינויי מפלסים באותו מפלס) - detects when two or more floors are assigned to the same Revit level but have different actual elevations/heights.

DEFINITION: An elevation change within the same level occurs when:
1. Two or more floors are assigned to the SAME Revit level (e.g., "Level 1")
2. These floors have DIFFERENT top surface elevations (Z coordinates)
3. The elevation difference exceeds the specified tolerance

This may indicate:
- Intentional split-level design (valid but should be documented)
- Modeling error (floors incorrectly assigned to same level)
- Ramps or stepped floor transitions
- Sunken or raised floor areas

Use this tool when user asks about:
- שינויי מפלסים באותו מפלס
- הפרשי גובה בין רצפות באותה קומה
- Elevation differences between floors on same level
- Split-level floors / stepped floors
- Floors at different heights on same level
- Floor elevation inconsistencies
- רצפות בגבהים שונים באותו מפלס""",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "EXTRACT from user query if they mention a level/floor/story in any language. Pass exactly as mentioned (e.g., 'Level 2', '3', 'קומה 3'). Omit if no level mentioned - checks all levels."
                },
                "toleranceCm": {
                    "type": "number",
                    "description": "Minimum elevation difference in cm to report (default 1cm - ignores tiny differences)",
                    "default": 1
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Include detailed information about each floor's elevation (default true)",
                    "default": True
                },
                "maxResults": {
                    "type": "integer",
                    "description": "Maximum number of levels to return (default 50)",
                    "default": 50
                }
            },
            "required": []
        }
    }
]
