"""
Profile modification tools - Wall profile reset and manipulation
"""

PROFILE_MODIFICATION_TOOLS = [
    {
        "name": "resetWallProfile",
        "description": "Reset a wall's profile to remove all Edit Profile modifications (geometric openings). This removes ALL profile edits and reverts the wall to its original rectangular shape. Use this when getWallOpenings shows geometric openings that cannot be deleted with deleteWallOpenings. Note: This is an all-or-nothing operation - you cannot selectively remove individual geometric openings.",
        "parameters": {
            "type": "object",
            "properties": {
                "wallId": {
                    "type": "string",
                    "description": "ID of the wall to reset. The wall must support profile editing (not curtain walls)."
                }
            },
            "required": ["wallId"]
        }
    }
]
