"""
View details tools - Get detailed information about specific views
"""

VIEW_DETAILS_TOOLS = [
    {
        "name": "getActiveView",
        "description": """Get information about the currently active view in Revit.
Returns view name, type, scale, detail level, associated level (if applicable), view template, and crop region status.
Use when user asks about the current view, active view, or 'what view am I in'.
Hebrew triggers: 'מה התצוגה הנוכחית', 'איזה תצוגה פתוחה', 'תצוגה פעילה', 'התצוגה הנוכחית'""",
        "parameters": {
            "type": "object",
            "properties": {},
            "required": []
        }
    },
    {
        "name": "getViewProperties",
        "description": """Get detailed properties of a specific view by name or ID.
Returns comprehensive view information including: name, type, scale, detail level, phase, view template, crop region, visibility/graphics settings summary, and applied filters.
Use when user wants detailed information about a specific view.
Hebrew triggers: 'פרטי תצוגה', 'מידע על תצוגה', 'הצג פרטים של תצוגה', 'מאפייני תצוגה'""",
        "parameters": {
            "type": "object",
            "properties": {
                "viewName": {
                    "type": "string",
                    "description": "The name of the view to get properties for (e.g., 'Level 1', 'Section 1', 'South Elevation'). Use exactly as shown in Revit Project Browser."
                },
                "viewId": {
                    "type": "string",
                    "description": "Alternative: The element ID of the view. Use this if you have the ID from a previous query."
                }
            },
            "required": []
        }
    }
]
