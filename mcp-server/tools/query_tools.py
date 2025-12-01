"""
Query tools - Read-only operations on Revit project
"""

QUERY_TOOLS = [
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
        "name": "listAllGrids",
        "description": "Lists all grid lines available in the project. Use when user asks what grids exist or wants to see all grids",
        "parameters": {
            "type": "object",
            "properties": {}
        }
    },
    {
        "name": "getFloorsByLevel",
        "description": "Gets detailed information about all floors on a specific level, including area, type, and whether each is a single floor or a complex multi-region floor. Use when user asks about floor area, floor details, or floor counts on a level (e.g., 'what is the floor area on level 3?', 'how many floors on level 1?', 'show me floor details')",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "Level name (e.g., 'Level 1', 'קומה 3', 'Ground Floor')"
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Whether to include detailed info about each floor (default true)",
                    "default": True
                }
            },
            "required": ["levelName"]
        }
    },
    {
        "name": "getWallsByType",
        "description": "Gets walls filtered by wall function type (architectural or structural). ALWAYS use this function when user asks specifically about 'architectural walls' (קירות אדריכליים) or 'structural walls' (קירות בטון/קונסטרוקטיביים). This provides accurate counts separated by wall function, not just category.",
        "parameters": {
            "type": "object",
            "properties": {
                "wallFunction": {
                    "type": "string",
                    "description": "Wall function type: 'architectural' for non-structural walls (partitions, curtain walls), 'structural' for load-bearing concrete/masonry walls, or 'all' for both with breakdown",
                    "enum": ["architectural", "structural", "all"]
                },
                "levelName": {
                    "type": "string",
                    "description": "Optional level name to filter walls by level"
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Whether to include detailed breakdown by wall type (default true)",
                    "default": True
                }
            },
            "required": ["wallFunction"]
        }
    },
    {
        "name": "listAllLevels",
        "description": "Lists all levels in the project with their elevations. Use when user asks about levels, floors, or wants to know what levels exist in the project.",
        "parameters": {
            "type": "object",
            "properties": {}
        }
    },
    {
        "name": "getProjectStatistics",
        "description": "Gets overall statistics about the Revit project including counts of major element categories (walls, doors, windows, rooms, floors, columns, etc.). Use when user asks for a summary or overview of the project, or asks 'how many' without specifying a category.",
        "parameters": {
            "type": "object",
            "properties": {
                "includeByLevel": {
                    "type": "boolean",
                    "description": "Whether to include breakdown by level (default false for faster response)",
                    "default": False
                }
            }
        }
    },
    {
        "name": "listAllWallTypes",
        "description": "Lists all wall types available in the project. Use when user asks about available wall types or wants to see what wall types exist.",
        "parameters": {
            "type": "object",
            "properties": {}
        }
    },
    {
        "name": "listAllDoorTypes",
        "description": "Lists all door types (families) available in the project. Use when user asks about available door types.",
        "parameters": {
            "type": "object",
            "properties": {}
        }
    },
    {
        "name": "listAllWindowTypes",
        "description": "Lists all window types (families) available in the project. Use when user asks about available window types.",
        "parameters": {
            "type": "object",
            "properties": {}
        }
    },
    {
        "name": "calculateElementVolume",
        "description": "Calculates the total volume of elements by category (columns, floors, walls, beams/structural framing). Use when user asks about volume (נפח), material quantity, concrete volume, or cubic meters of elements. Supports filtering by level. Returns volume in cubic meters (m³).",
        "parameters": {
            "type": "object",
            "properties": {
                "categoryName": {
                    "type": "string",
                    "description": "Category of elements to calculate volume for. Supported: 'Columns'/'Structural Columns' (עמודים), 'Floors' (רצפות), 'Walls' (קירות), 'Beams'/'Structural Framing' (קורות)",
                    "enum": ["Columns", "Structural Columns", "Floors", "Walls", "Beams", "Structural Framing"]
                },
                "levelName": {
                    "type": "string",
                    "description": "Optional level name to filter elements (e.g., 'Level 1', 'קומה 1')"
                },
                "wallFunction": {
                    "type": "string",
                    "description": "For walls only: filter by function type - 'architectural' for partitions, 'structural' for load-bearing/concrete walls, 'all' for both",
                    "enum": ["architectural", "structural", "all"]
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Whether to include breakdown by element type (default true)",
                    "default": True
                }
            },
            "required": ["categoryName"]
        }
    },
    {
        "name": "findOverlappingElements",
        "description": "Finds overlapping/duplicate elements at the same location (clash detection). Use when user asks about duplicates, overlaps, clashes, elements at same position, or 'כפולים'/'חופפים' in Hebrew. Detects columns at same point, walls/beams on same line, etc.",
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
    },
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
                    "description": "Optional level name to filter elements (e.g., 'Level 1')"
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
    },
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
    },
    {
        "name": "analyzeFloorConnections",
        "description": "Analyzes floor connectivity - finds floors that don't have walls or columns connected to them, or floors with insufficient structural support. Use when user asks about orphan floors, floor support, floors without walls/columns, floor structural analysis, or 'רצפה ללא קירות' / 'רצפה יתומה' / 'רצפה לא מחוברת' in Hebrew. Can also find which walls/columns ARE connected to each floor.",
        "parameters": {
            "type": "object",
            "properties": {
                "analysisType": {
                    "type": "string",
                    "description": "Type of analysis: 'orphan_floors' (floors with no connections), 'low_support' (floors with few connections), 'full_analysis' (detailed connectivity for all floors), 'floor_details' (show what's connected to specific floor by ID)",
                    "enum": ["orphan_floors", "low_support", "full_analysis", "floor_details"]
                },
                "floorId": {
                    "type": "string",
                    "description": "Specific floor ID to analyze (only for 'floor_details' analysis type)"
                },
                "levelName": {
                    "type": "string",
                    "description": "Optional level name to limit analysis to specific level"
                },
                "minConnections": {
                    "type": "integer",
                    "description": "Minimum number of walls/columns a floor should have connected (default 3 for low_support check)",
                    "default": 3
                },
                "tolerance": {
                    "type": "number",
                    "description": "Distance tolerance in cm for considering elements as connected (default 15cm)",
                    "default": 15
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Whether to include detailed list of connected elements (default true)",
                    "default": True
                },
                "maxResults": {
                    "type": "integer",
                    "description": "Maximum number of floors to return (default 50)",
                    "default": 50
                }
            },
            "required": ["analysisType"]
        }
    },
    {
        "name": "getWallOpenings",
        "description": "Gets all openings (doors and windows) in a specific wall. Shows details about each opening including dimensions, position along wall, and type. Use when user asks about openings, doors, or windows in a specific wall (e.g., 'show openings in wall 12345', 'what doors are in this wall?', 'פתחים בקיר', 'מה יש בקיר הזה')",
        "parameters": {
            "type": "object",
            "properties": {
                "wallId": {
                    "type": "string",
                    "description": "Wall element ID as string"
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Include detailed information about each opening including dimensions and position (default true)",
                    "default": True
                }
            },
            "required": ["wallId"]
        }
    },
    {
        "name": "analyzeWallOpenings",
        "description": "Comprehensive analysis of openings in all walls or walls on a specific level. Shows which walls have openings, which don't, opening density, and statistics. Use when user asks to analyze openings across multiple walls (e.g., 'analyze wall openings', 'which walls have doors?', 'show me walls without windows', 'נתח פתחים בקירות', 'אילו קירות יש להם דלתות', 'קירות ללא חלונות')",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "Optional level name to filter walls (e.g., 'Level 1', 'L01', 'קומה 2')"
                },
                "wallFunction": {
                    "type": "string",
                    "description": "Optional wall function filter: 'architectural' for partitions, 'structural' for load-bearing/concrete walls",
                    "enum": ["architectural", "structural"]
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Include detailed information about each wall including opening density and positions (default true)",
                    "default": True
                }
            },
            "required": []
        }
    },
    {
        "name": "getOpeningsByType",
        "description": "Gets all openings of a specific type (doors or windows) in the project with filtering options. Groups by type, shows hosted vs orphaned openings, and provides statistics. Use when user asks about all doors or all windows (e.g., 'show all doors', 'list windows', 'כל הדלתות', 'חלונות בפרויקט', 'דלתות בקומה 2')",
        "parameters": {
            "type": "object",
            "properties": {
                "openingType": {
                    "type": "string",
                    "description": "Type of opening: 'door' or 'window' (also supports Hebrew: 'דלת' or 'חלון')",
                    "enum": ["door", "doors", "window", "windows", "דלת", "דלתות", "חלון", "חלונות"]
                },
                "levelName": {
                    "type": "string",
                    "description": "Optional level name to filter results (e.g., 'Level 1', 'קומה 3')"
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Include detailed information about each opening and its host wall (default true)",
                    "default": True
                },
                "limit": {
                    "type": "integer",
                    "description": "Maximum number of results to return (default 50)",
                    "default": 50
                }
            },
            "required": ["openingType"]
        }
    }
]
