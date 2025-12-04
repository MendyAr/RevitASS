"""
Disconnection detection tools - Finding floating/unsupported and multi-level elements
"""

DISCONNECTION_TOOLS = [
    {
        "name": "findMultiLevelElements",
        "description": "Finds elements that span across multiple levels (e.g., walls that go through 2+ floors, columns spanning multiple stories). Use when user asks about elements spanning levels, multi-story walls/columns, elements on multiple floors, or 'קיר שמתקיים ביותר ממפלס אחד' / 'עמוד שעובר בין קומות' in Hebrew. Also detects the base and top constraints of elements.",
        "parameters": {
            "type": "object",
            "properties": {
                "categoryName": {
                    "type": "string",
                    "description": "Category to check: 'Walls' (קירות), 'Columns' (עמודים), 'All' (check walls and columns)",
                    "enum": ["Walls", "Columns", "All"]
                },
                "minLevelsSpanned": {
                    "type": "integer",
                    "description": "Minimum number of levels an element must span to be included (default 2)",
                    "default": 2
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Whether to include detailed info about each element's base/top constraints (default true)",
                    "default": True
                },
                "maxResults": {
                    "type": "integer",
                    "description": "Maximum number of elements to return (default 50)",
                    "default": 50
                }
            },
            "required": ["categoryName"]
        }
    },
    {
        "name": "findDisconnectedElements",
        "description": "Finds 'floating' or disconnected elements - elements that are not properly connected to other elements. Detects: columns not on floors, beams not connected to columns/walls, walls not connected at ends, doors/windows not in walls, floors not supported by walls/columns. Use when user asks about floating elements, disconnected elements, orphan elements, structural integrity, or 'אלמנט צף' / 'לא מחובר' in Hebrew.",
        "parameters": {
            "type": "object",
            "properties": {
                "checkType": {
                    "type": "string",
                    "description": "Type of disconnection check: 'columns_no_floor' (columns not on floors), 'beams_no_support' (beams not connected to columns/walls), 'walls_no_connection' (walls with free ends), 'doors_no_host' (doors/windows not in walls), 'floors_no_support' (floors not supported), 'all' (run all checks)",
                    "enum": ["columns_no_floor", "beams_no_support", "walls_no_connection", "doors_no_host", "floors_no_support", "all"]
                },
                "levelName": {
                    "type": "string",
                    "description": "Optional level name to limit check to specific level"
                },
                "tolerance": {
                    "type": "number",
                    "description": "Distance tolerance in cm for considering elements as connected (default 10cm)",
                    "default": 10
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Whether to include detailed info about each disconnected element (default true)",
                    "default": True
                },
                "maxResults": {
                    "type": "integer",
                    "description": "Maximum number of results per check type (default 50)",
                    "default": 50
                }
            },
            "required": ["checkType"]
        }
    }
]
