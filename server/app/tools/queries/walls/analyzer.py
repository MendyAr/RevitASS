"""
Wall analyzer tools - Filtering and analyzing walls by type and function
"""

WALL_ANALYZER_TOOLS = [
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
                    "description": "EXTRACT from user query if they mention a level/floor/story in any language. Pass exactly as mentioned (e.g., 'Level 2', '3', 'קומה 3'). Omit if no level mentioned."
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Whether to include detailed breakdown by wall type (default true)",
                    "default": True
                }
            },
            "required": ["wallFunction"]
        }
    }
]
