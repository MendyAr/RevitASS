"""
Opening deletion tools - Deleting generic openings (void cuts) from walls
"""

OPENING_DELETION_TOOLS = [
    {
        "name": "deleteWallOpenings",
        "description": "Delete generic openings (void cuts) from a specific wall. Use after getWallOpenings or analyzeWallOpenings to identify opening IDs. This deletes Opening elements only - NOT doors/windows (use deleteElement for those) and NOT Edit Profile modifications (cannot be deleted via API - they are geometry, not elements). Hebrew triggers: 'מחק פתחים בקיר', 'הסר פתחים מהקיר', 'מחק את הפתחים הגנריים'",
        "parameters": {
            "type": "object",
            "properties": {
                "wallId": {
                    "type": "string",
                    "description": "ID of the wall containing the openings to delete"
                },
                "openingIds": {
                    "type": "array",
                    "items": {"type": "string"},
                    "description": "Optional: Specific opening IDs to delete (e.g., ['12345', '12346']). If not provided, deletes ALL generic openings in the wall."
                }
            },
            "required": ["wallId"]
        }
    }
]
