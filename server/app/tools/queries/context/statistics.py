"""
Statistics tools - Getting project-wide statistics
"""

STATISTICS_TOOLS = [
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
    }
]
