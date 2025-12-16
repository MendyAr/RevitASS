"""
Sheet creation tools - View sheets with title blocks
"""

SHEET_CREATION_TOOLS = [
    {
        "name": "createSheet",
        "description": """Creates a new view sheet with title block.
Use when user asks to create a sheet, drawing sheet, or גיליון.
The sheet will be empty - use placeViewOnSheet to add views to it.""",
        "parameters": {
            "type": "object",
            "properties": {
                "sheetNumber": {
                    "type": "string",
                    "description": "Sheet number (e.g., 'A101', 'S-001', 'E-201')"
                },
                "sheetName": {
                    "type": "string",
                    "description": "Sheet name/title (e.g., 'Floor Plan Level 1', 'תכנית קומת קרקע')"
                },
                "titleBlockName": {
                    "type": "string",
                    "description": "Optional: Title block family name to use. If not specified, uses the first available title block in the project."
                }
            },
            "required": ["sheetNumber", "sheetName"]
        }
    }
]
