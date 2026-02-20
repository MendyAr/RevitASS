"""
View listing tools - List views and view templates in the project
"""

VIEW_LISTING_TOOLS = [
    {
        "name": "listViews",
        "description": """List all views in the project, optionally filtered by view type.
Returns view name, type, level (if applicable), scale, and detail level.
Use when user asks about views, plans, sections, elevations, 3D views, schedules, etc.
Hebrew triggers: 'הצג תצוגות', 'רשימת תצוגות', 'מה התצוגות בפרויקט', 'הצג חתכים', 'הצג תוכניות קומה', 'הצג גיזות'""",
        "parameters": {
            "type": "object",
            "properties": {
                "viewType": {
                    "type": "string",
                    "description": "Optional filter by view type. Supported: FloorPlan, CeilingPlan, Section, Elevation, ThreeD, Schedule, Legend, DraftingView, Detail, AreaPlan, EngineeringPlan, Sheet, Walkthrough, Rendering. Hebrew: תוכנית קומה, תוכנית תקרה, חתך, חזית, תלת מימד, לוח זמנים, מקרא, שרטוט",
                    "enum": ["FloorPlan", "CeilingPlan", "Section", "Elevation", "ThreeD", "Schedule", "Legend", "DraftingView", "Detail", "AreaPlan", "EngineeringPlan", "Sheet", "Walkthrough", "Rendering", "All"]
                },
                "includeTemplates": {
                    "type": "boolean",
                    "description": "Include view templates in the list (default: false). View templates are used to apply consistent settings to views.",
                    "default": False
                },
                "limit": {
                    "type": "integer",
                    "description": "Maximum number of views to return (default: 100)",
                    "default": 100
                }
            },
            "required": []
        }
    },
    {
        "name": "listViewTemplates",
        "description": """List all view templates available in the project.
View templates store view settings (scale, detail level, V/G overrides, filters) that can be applied to multiple views.
Use when user asks about templates, view templates, or wants to apply consistent settings.
Hebrew triggers: 'הצג תבניות תצוגה', 'רשימת תבניות', 'מה התבניות בפרויקט', 'תבניות'""",
        "parameters": {
            "type": "object",
            "properties": {
                "viewType": {
                    "type": "string",
                    "description": "Optional filter by view type the template is for. Supported: FloorPlan, CeilingPlan, Section, Elevation, ThreeD, Schedule, Legend, Detail, All",
                    "enum": ["FloorPlan", "CeilingPlan", "Section", "Elevation", "ThreeD", "Schedule", "Legend", "Detail", "All"]
                }
            },
            "required": []
        }
    }
]
