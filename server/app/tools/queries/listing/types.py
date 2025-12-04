"""
Type listing tools - Listing available wall, door, window, floor, ceiling, beam, and column types
"""

TYPE_LISTING_TOOLS = [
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
        "name": "listAllFloorTypes",
        "description": "Lists all floor/slab types available in the project with their thickness. Use when user asks about available floor types, slab types, or 'סוגי רצפות'.",
        "parameters": {
            "type": "object",
            "properties": {}
        }
    },
    {
        "name": "listAllCeilingTypes",
        "description": "Lists all ceiling types available in the project. Use when user asks about available ceiling types or 'סוגי תקרות'.",
        "parameters": {
            "type": "object",
            "properties": {}
        }
    },
    {
        "name": "listAllBeamTypes",
        "description": "Lists all structural beam/framing types with section dimensions. Use when user asks about beam types, structural framing types, or 'סוגי קורות'.",
        "parameters": {
            "type": "object",
            "properties": {}
        }
    },
    {
        "name": "listAllColumnTypes",
        "description": "Lists all structural column types with section dimensions. Use when user asks about column types or 'סוגי עמודים'.",
        "parameters": {
            "type": "object",
            "properties": {}
        }
    }
]
