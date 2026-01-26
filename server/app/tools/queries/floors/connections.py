"""
Floor connection tools - Analyzing floor connectivity with walls and columns
"""

FLOOR_CONNECTION_TOOLS = [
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
                    "description": "EXTRACT from user query if they mention a level/floor/story in any language. Pass exactly as mentioned (e.g., 'Level 2', '3', 'קומה 3'). Omit if no level mentioned."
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
    }
]
