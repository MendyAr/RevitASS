"""
View management tools - Switch, rename, delete, and configure views
"""

VIEW_MANAGEMENT_TOOLS = [
    {
        "name": "switchToView",
        "description": """Switch to (activate) a specific view by name or ID.
Makes the specified view the active view in Revit.
Use when user wants to open a view, switch to a view, go to a view, or עבור לתצוגה.
Hebrew triggers: 'עבור לתצוגה', 'פתח תצוגה', 'הצג', 'עבור ל', 'פתח את'""",
        "parameters": {
            "type": "object",
            "properties": {
                "viewName": {
                    "type": "string",
                    "description": "Name of the view to switch to (e.g., 'Level 1', 'Section 1', 'South Elevation')."
                },
                "viewId": {
                    "type": "string",
                    "description": "Alternative: Element ID of the view to switch to."
                }
            },
            "required": []
        }
    },
    {
        "name": "renameView",
        "description": """Rename an existing view.
Changes the name of a view as shown in the Project Browser.
Use when user wants to rename a view or שנה שם תצוגה.
Hebrew triggers: 'שנה שם תצוגה', 'תן שם חדש לתצוגה', 'שנה את שם'""",
        "parameters": {
            "type": "object",
            "properties": {
                "viewName": {
                    "type": "string",
                    "description": "Current name of the view to rename."
                },
                "viewId": {
                    "type": "string",
                    "description": "Alternative: Element ID of the view to rename."
                },
                "newName": {
                    "type": "string",
                    "description": "The new name for the view."
                }
            },
            "required": ["newName"]
        }
    },
    {
        "name": "deleteView",
        "description": """Delete a view from the project.
IMPORTANT: This is a destructive operation. The view and all its view-specific annotations will be permanently deleted.
Cannot delete views that are placed on sheets - remove from sheets first.
Use when user explicitly wants to delete a view or מחק תצוגה.
Hebrew triggers: 'מחק תצוגה', 'הסר תצוגה', 'מחק את'""",
        "parameters": {
            "type": "object",
            "properties": {
                "viewName": {
                    "type": "string",
                    "description": "Name of the view to delete."
                },
                "viewId": {
                    "type": "string",
                    "description": "Alternative: Element ID of the view to delete."
                }
            },
            "required": []
        }
    },
    {
        "name": "applyViewTemplate",
        "description": """Apply a view template to one or more views.
View templates control view properties like scale, detail level, V/G overrides, and filters.
Use when user wants to apply a template, set view settings, or החל תבנית תצוגה.
Hebrew triggers: 'החל תבנית', 'החל תבנית תצוגה', 'הגדר תבנית'""",
        "parameters": {
            "type": "object",
            "properties": {
                "viewName": {
                    "type": "string",
                    "description": "Name of the view to apply the template to."
                },
                "viewId": {
                    "type": "string",
                    "description": "Alternative: Element ID of the view."
                },
                "templateName": {
                    "type": "string",
                    "description": "Name of the view template to apply. Use listViewTemplates to see available templates."
                },
                "removeTemplate": {
                    "type": "boolean",
                    "description": "If true, removes the template from the view instead of applying one. Default: false",
                    "default": False
                }
            },
            "required": ["templateName"]
        }
    },
    {
        "name": "setViewScale",
        "description": """Set the scale of a view.
Scale determines the ratio between drawing size and actual size (e.g., 1:100 means 1cm on paper = 100cm in reality).
Common scales: 1:50, 1:100, 1:200, 1:500 for plans; 1:20, 1:50 for details.
Use when user wants to change scale, set scale, or שנה קנה מידה.
Hebrew triggers: 'שנה קנה מידה', 'הגדר סקאלה', 'קנה מידה 1:100'""",
        "parameters": {
            "type": "object",
            "properties": {
                "viewName": {
                    "type": "string",
                    "description": "Name of the view to set scale for."
                },
                "viewId": {
                    "type": "string",
                    "description": "Alternative: Element ID of the view."
                },
                "scale": {
                    "type": "integer",
                    "description": "The scale denominator. For 1:100, enter 100. For 1:50, enter 50. Common values: 20, 50, 100, 200, 500"
                }
            },
            "required": ["scale"]
        }
    },
    {
        "name": "setViewDetailLevel",
        "description": """Set the detail level of a view.
Detail level controls how much detail is shown in the view:
- Coarse: Simplified representation, fastest performance
- Medium: Moderate detail, good balance
- Fine: Full detail, best quality but slower
Use when user wants to change detail level, coarse/medium/fine, or רמת פירוט.
Hebrew triggers: 'שנה רמת פירוט', 'הגדר פירוט', 'רמת פירוט גסה/בינונית/עדינה'""",
        "parameters": {
            "type": "object",
            "properties": {
                "viewName": {
                    "type": "string",
                    "description": "Name of the view to set detail level for."
                },
                "viewId": {
                    "type": "string",
                    "description": "Alternative: Element ID of the view."
                },
                "detailLevel": {
                    "type": "string",
                    "description": "The detail level to set. Hebrew: גס, בינוני, עדין",
                    "enum": ["Coarse", "Medium", "Fine"]
                }
            },
            "required": ["detailLevel"]
        }
    }
]
