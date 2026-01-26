"""
Beam slope tools - Detecting and analyzing sloped beams
"""

BEAM_SLOPE_TOOLS = [
    {
        "name": "findSlopedBeams",
        "description": "Find beams that are sloped (not horizontal). Detects beams where start and end points have different Z elevations. Use when user asks about sloped beams, tilted beams, inclined beams, diagonal beams, raking beams, or in Hebrew: 'קורות משופעות', 'קורה בשיפוע', 'קורות נטויות', 'קורות באלכסון', 'האם יש קורה משופעת?'. Returns beam ID, slope angle, slope percentage, direction, and elevation difference.",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "EXTRACT from user query if they mention a level/floor/story in any language. Pass exactly as mentioned (e.g., 'Level 2', '3', 'קומה 3'). Omit if no level mentioned."
                },
                "minSlopeAngle": {
                    "type": "number",
                    "description": "Minimum slope angle in degrees to consider as sloped (default 1.0). Beams with smaller slopes are considered horizontal.",
                    "default": 1.0
                },
                "includeDetails": {
                    "type": "boolean",
                    "description": "Include detailed slope information: angle, percentage, direction, start/end elevations (default true)",
                    "default": True
                },
                "maxResults": {
                    "type": "integer",
                    "description": "Maximum number of sloped beams to return (default 100)",
                    "default": 100
                }
            },
            "required": []
        }
    }
]
