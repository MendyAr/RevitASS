"""
Command tools - Write operations on Revit project (create, modify, delete)
"""

COMMAND_TOOLS = [
    {
        "name": "createWall",
        "description": """Creates a wall. Supports THREE modes:
1. Between two parallel grids: gridStart='A', gridEnd='B' (wall from grid A to grid B)
2. Between two grid intersections (POINTS): startPoint='A1', endPoint='A3' (wall from point A1 to point A3, where A1 = Grid A ∩ Grid 1)
3. Multi-level: add baseLevelName + topLevelName for walls spanning floors

IMPORTANT: When user says 'point A1' or 'נקודה A1' or 'from A1 to B3', use startPoint/endPoint parameters!
Grid intersection notation: 'A1' = intersection of Grid A and Grid 1""",
        "parameters": {
            "type": "object",
            "properties": {
                "startPoint": {
                    "type": "string",
                    "description": "Start point as grid intersection (e.g., 'A1' = Grid A ∩ Grid 1, 'B3' = Grid B ∩ Grid 3). Use this when user specifies POINTS like 'from A1 to A3'"
                },
                "endPoint": {
                    "type": "string",
                    "description": "End point as grid intersection (e.g., 'A3', 'C2'). Use with startPoint for point-to-point walls"
                },
                "gridStart": {
                    "type": "string",
                    "description": "Starting grid name for grid-to-grid walls (e.g., 'A', 'B'). Use when creating wall between two parallel grids"
                },
                "gridEnd": {
                    "type": "string",
                    "description": "Ending grid name for grid-to-grid walls (e.g., 'B', 'C'). Use with gridStart"
                },
                "levelName": {
                    "type": "string",
                    "description": "Level name (e.g., 'Level 1', 'Level 2'). Use with height parameter"
                },
                "height": {
                    "type": "number",
                    "description": "Wall height in mm (e.g., 3000 for 3 meters). Use with levelName"
                },
                "baseLevelName": {
                    "type": "string",
                    "description": "Base level for multi-level wall (e.g., 'Level 1')"
                },
                "topLevelName": {
                    "type": "string",
                    "description": "Top level for multi-level wall (e.g., 'Level 2')"
                },
                "wallType": {
                    "type": "string",
                    "description": "Wall type name (optional). Use 'structural' or 'concrete' for structural walls"
                }
            },
            "required": []
        }
    },
    {
        "name": "modifyElementParameter",
        "description": "Modifies a parameter of an existing element. Use when user asks to change/update/modify an element property",
        "parameters": {
            "type": "object",
            "properties": {
                "elementId": {
                    "type": "string",
                    "description": "Element ID as string"
                },
                "parameterName": {
                    "type": "string",
                    "description": "Parameter name to modify (e.g., 'Height', 'Width', 'Comments', 'Mark')"
                },
                "newValue": {
                    "type": "string",
                    "description": "New value for the parameter"
                }
            },
            "required": ["elementId", "parameterName", "newValue"]
        }
    },
    {
        "name": "deleteElement",
        "description": "Deletes an element from the project. Use when user asks to delete/remove an element",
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
        "name": "moveElement",
        "description": "Moves an element to a new location. Use when user asks to move/relocate an element",
        "parameters": {
            "type": "object",
            "properties": {
                "elementId": {
                    "type": "string",
                    "description": "Element ID as string"
                },
                "deltaX": {
                    "type": "number",
                    "description": "Move distance in X direction (mm)"
                },
                "deltaY": {
                    "type": "number",
                    "description": "Move distance in Y direction (mm)"
                },
                "deltaZ": {
                    "type": "number",
                    "description": "Move distance in Z direction (mm)"
                }
            },
            "required": ["elementId", "deltaX", "deltaY", "deltaZ"]
        }
    },
    {
        "name": "createDoor",
        "description": "Creates a door in a wall. Use when user asks to add/create/insert a door in a wall",
        "parameters": {
            "type": "object",
            "properties": {
                "wallId": {
                    "type": "string",
                    "description": "Wall element ID where door will be placed"
                },
                "positionAlongWall": {
                    "type": "number",
                    "description": "Position along wall from start point in mm (e.g., 1500 for 1.5m from wall start)"
                },
                "levelName": {
                    "type": "string",
                    "description": "Level name (e.g., 'Level 1')"
                },
                "doorType": {
                    "type": "string",
                    "description": "Optional door type/family name"
                }
            },
            "required": ["wallId", "positionAlongWall", "levelName"]
        }
    },
    {
        "name": "createWindow",
        "description": "Creates a window in a wall. Use when user asks to add/create/insert a window in a wall",
        "parameters": {
            "type": "object",
            "properties": {
                "wallId": {
                    "type": "string",
                    "description": "Wall element ID where window will be placed"
                },
                "positionAlongWall": {
                    "type": "number",
                    "description": "Position along wall from start point in mm"
                },
                "sillHeight": {
                    "type": "number",
                    "description": "Window sill height from floor in mm (e.g., 900 for 90cm)"
                },
                "levelName": {
                    "type": "string",
                    "description": "Level name (e.g., 'Level 1')"
                },
                "windowType": {
                    "type": "string",
                    "description": "Optional window type/family name"
                }
            },
            "required": ["wallId", "positionAlongWall", "sillHeight", "levelName"]
        }
    },
    {
        "name": "createFloor",
        "description": "Creates a floor slab with given boundary points. Use when user asks to create a floor/slab",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "Level name where floor will be created"
                },
                "boundaryPoints": {
                    "type": "string",
                    "description": "Boundary points as string in format 'x1,y1;x2,y2;x3,y3' (coordinates in mm). Must form a closed loop."
                },
                "floorType": {
                    "type": "string",
                    "description": "Optional floor type name"
                }
            },
            "required": ["levelName", "boundaryPoints"]
        }
    },
    {
        "name": "createRoom",
        "description": "Creates a room tag at a specific location. Use when user asks to create/add/tag a room. The room will automatically detect its boundaries from surrounding walls.",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "Level name where room will be created"
                },
                "x": {
                    "type": "number",
                    "description": "X coordinate in mm (point inside the desired room space)"
                },
                "y": {
                    "type": "number",
                    "description": "Y coordinate in mm (point inside the desired room space)"
                },
                "roomName": {
                    "type": "string",
                    "description": "Optional room name (e.g., 'Living Room', 'Kitchen')"
                },
                "roomNumber": {
                    "type": "string",
                    "description": "Optional room number (e.g., '101', 'A-01')"
                }
            },
            "required": ["levelName", "x", "y"]
        }
    },
    {
        "name": "deleteElementsByFilter",
        "description": "Deletes multiple elements by filter criteria (category and/or level). Use when user asks to delete all elements of a type on a level (e.g., 'delete all walls on level 2', 'remove all doors from level 1', 'מחק את כל הקירות במפלס 2'). IMPORTANT: This is a destructive operation - always use dryRun=true first to show count, then confirm with user before actual deletion.",
        "parameters": {
            "type": "object",
            "properties": {
                "categoryName": {
                    "type": "string",
                    "description": "Category of elements to delete (e.g., 'Walls', 'Doors', 'Windows', 'Floors', 'Structural Columns')"
                },
                "levelName": {
                    "type": "string",
                    "description": "Level name to filter elements (e.g., 'Level 1', 'קומה 2')"
                },
                "wallFunction": {
                    "type": "string",
                    "description": "For walls only: filter by function type - 'architectural' for partitions, 'structural' for load-bearing walls, or 'all' for both",
                    "enum": ["architectural", "structural", "all"]
                },
                "dryRun": {
                    "type": "boolean",
                    "description": "If true, only returns count of elements that would be deleted without actually deleting them. Use this first to confirm with user before actual deletion.",
                    "default": True
                }
            },
            "required": ["categoryName"]
        }
    },
    {
        "name": "createColumn",
        "description": "Creates a structural column at grid intersection. Use when user asks to create/add a column at a specific location.",
        "parameters": {
            "type": "object",
            "properties": {
                "gridX": {
                    "type": "string",
                    "description": "X-axis grid name (e.g., 'A', 'B', '1')"
                },
                "gridY": {
                    "type": "string",
                    "description": "Y-axis grid name (e.g., '1', '2', 'A')"
                },
                "baseLevelName": {
                    "type": "string",
                    "description": "Base level name (e.g., 'Level 1')"
                },
                "topLevelName": {
                    "type": "string",
                    "description": "Top level name (e.g., 'Level 2')"
                },
                "columnType": {
                    "type": "string",
                    "description": "Optional column type/family name"
                }
            },
            "required": ["gridX", "gridY", "baseLevelName", "topLevelName"]
        }
    },
    {
        "name": "createBeam",
        "description": "Creates a structural beam between two grid intersections. Use when user asks to create/add a beam.",
        "parameters": {
            "type": "object",
            "properties": {
                "startGridX": {
                    "type": "string",
                    "description": "Starting X-axis grid name"
                },
                "startGridY": {
                    "type": "string",
                    "description": "Starting Y-axis grid name"
                },
                "endGridX": {
                    "type": "string",
                    "description": "Ending X-axis grid name"
                },
                "endGridY": {
                    "type": "string",
                    "description": "Ending Y-axis grid name"
                },
                "levelName": {
                    "type": "string",
                    "description": "Level name for the beam"
                },
                "beamType": {
                    "type": "string",
                    "description": "Optional beam type/family name"
                }
            },
            "required": ["startGridX", "startGridY", "endGridX", "endGridY", "levelName"]
        }
    },
    {
        "name": "createCeiling",
        "description": "Creates a ceiling with given boundary points. Use when user asks to create a ceiling.",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "Level name where ceiling will be created"
                },
                "boundaryPoints": {
                    "type": "string",
                    "description": "Boundary points as string in format 'x1,y1;x2,y2;x3,y3' (coordinates in mm)"
                },
                "ceilingType": {
                    "type": "string",
                    "description": "Optional ceiling type name"
                },
                "heightOffset": {
                    "type": "number",
                    "description": "Height offset from level in mm (default 2700)"
                }
            },
            "required": ["levelName", "boundaryPoints"]
        }
    },
    {
        "name": "createGrid",
        "description": "Creates a new grid line. Use when user asks to add a grid.",
        "parameters": {
            "type": "object",
            "properties": {
                "gridName": {
                    "type": "string",
                    "description": "Name for the new grid (e.g., 'A', '1', 'E2')"
                },
                "startX": {
                    "type": "number",
                    "description": "Start point X coordinate in mm"
                },
                "startY": {
                    "type": "number",
                    "description": "Start point Y coordinate in mm"
                },
                "endX": {
                    "type": "number",
                    "description": "End point X coordinate in mm"
                },
                "endY": {
                    "type": "number",
                    "description": "End point Y coordinate in mm"
                }
            },
            "required": ["gridName", "startX", "startY", "endX", "endY"]
        }
    },
    {
        "name": "createLevel",
        "description": "Creates a new level at specified elevation. Use when user asks to add a level/floor.",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "Name for the new level (e.g., 'Level 3', 'Roof')"
                },
                "elevation": {
                    "type": "number",
                    "description": "Elevation in mm from project base (e.g., 6000 for 6 meters)"
                }
            },
            "required": ["levelName", "elevation"]
        }
    },
    {
        "name": "deleteElementsBetweenGrids",
        "description": "Deletes elements located between two grid lines. Use when user asks to delete elements between specific grids (e.g., 'delete walls between grid A and B'). IMPORTANT: Always use dryRun=true first.",
        "parameters": {
            "type": "object",
            "properties": {
                "gridName1": {
                    "type": "string",
                    "description": "First grid name"
                },
                "gridName2": {
                    "type": "string",
                    "description": "Second grid name"
                },
                "categoryName": {
                    "type": "string",
                    "description": "Category of elements to delete (e.g., 'Walls', 'Doors')"
                },
                "levelName": {
                    "type": "string",
                    "description": "Optional level name to filter"
                },
                "dryRun": {
                    "type": "boolean",
                    "description": "If true, only returns count without deleting. Always use true first!",
                    "default": True
                }
            },
            "required": ["gridName1", "gridName2", "categoryName"]
        }
    },
    {
        "name": "copyElement",
        "description": "Copies an element with an offset. Use when user asks to copy/duplicate an element.",
        "parameters": {
            "type": "object",
            "properties": {
                "elementId": {
                    "type": "string",
                    "description": "Element ID to copy"
                },
                "deltaX": {
                    "type": "number",
                    "description": "Offset in X direction (mm)"
                },
                "deltaY": {
                    "type": "number",
                    "description": "Offset in Y direction (mm)"
                },
                "deltaZ": {
                    "type": "number",
                    "description": "Offset in Z direction (mm)"
                }
            },
            "required": ["elementId", "deltaX", "deltaY", "deltaZ"]
        }
    },
    {
        "name": "copyElementToLevel",
        "description": "Copies an element to another level. Use when user asks to copy an element to a different floor/level.",
        "parameters": {
            "type": "object",
            "properties": {
                "elementId": {
                    "type": "string",
                    "description": "Element ID to copy"
                },
                "targetLevelName": {
                    "type": "string",
                    "description": "Target level name (e.g., 'Level 2')"
                }
            },
            "required": ["elementId", "targetLevelName"]
        }
    },
    {
        "name": "rotateElement",
        "description": "Rotates an element by a specified angle. Use when user asks to rotate an element.",
        "parameters": {
            "type": "object",
            "properties": {
                "elementId": {
                    "type": "string",
                    "description": "Element ID to rotate"
                },
                "angle": {
                    "type": "number",
                    "description": "Rotation angle in degrees (positive = counter-clockwise)"
                }
            },
            "required": ["elementId", "angle"]
        }
    }
]
