"""
View creation tools - Create new views in Revit
"""

VIEW_CREATION_TOOLS = [
    {
        "name": "createFloorPlan",
        "description": """Create a new floor plan view for a specified level.
Creates a standard floor plan view showing the model from above at that level.
Use when user wants to create a new floor plan, plan view, or תוכנית קומה.
Hebrew triggers: 'צור תוכנית קומה', 'תוכנית קומה חדשה', 'הוסף תוכנית'""",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "The level to create the floor plan for. Pass exactly as mentioned (e.g., 'Level 1', 'Ground Floor', 'קומה 1')"
                },
                "viewName": {
                    "type": "string",
                    "description": "Optional custom name for the view. If not provided, Revit will auto-name based on level."
                },
                "viewTemplate": {
                    "type": "string",
                    "description": "Optional view template to apply to the new view."
                }
            },
            "required": ["levelName"]
        }
    },
    {
        "name": "createCeilingPlan",
        "description": """Create a new ceiling plan (Reflected Ceiling Plan / RCP) view for a specified level.
Shows the ceiling from below, commonly used for lighting, HVAC, and ceiling design.
Use when user wants to create a ceiling plan, RCP, or תוכנית תקרה.
Hebrew triggers: 'צור תוכנית תקרה', 'RCP חדש', 'תוכנית תקרה חדשה'""",
        "parameters": {
            "type": "object",
            "properties": {
                "levelName": {
                    "type": "string",
                    "description": "The level to create the ceiling plan for. Pass exactly as mentioned."
                },
                "viewName": {
                    "type": "string",
                    "description": "Optional custom name for the view."
                },
                "viewTemplate": {
                    "type": "string",
                    "description": "Optional view template to apply to the new view."
                }
            },
            "required": ["levelName"]
        }
    },
    {
        "name": "createSection",
        "description": """Create a new section view cutting through the model.
Section views show a vertical cut through the building.
Requires a crop box defined by start point, end point, and height range.
Use when user wants to create a section, cross-section, or חתך.
Hebrew triggers: 'צור חתך', 'חתך חדש', 'הוסף חתך'""",
        "parameters": {
            "type": "object",
            "properties": {
                "startPoint": {
                    "type": "string",
                    "description": "Start point of the section line as 'X,Y' in project coordinates (cm). Example: '0,500'"
                },
                "endPoint": {
                    "type": "string",
                    "description": "End point of the section line as 'X,Y' in project coordinates (cm). Example: '1000,500'"
                },
                "bottomElevation": {
                    "type": "number",
                    "description": "Bottom of the section view in cm from project base (default: -100)"
                },
                "topElevation": {
                    "type": "number",
                    "description": "Top of the section view in cm from project base (default: 1000)"
                },
                "farClipOffset": {
                    "type": "number",
                    "description": "Distance from section line to far clip plane in cm (depth of view). Default: 1000"
                },
                "viewName": {
                    "type": "string",
                    "description": "Optional custom name for the section view."
                },
                "viewTemplate": {
                    "type": "string",
                    "description": "Optional view template to apply."
                }
            },
            "required": ["startPoint", "endPoint"]
        }
    },
    {
        "name": "createElevation",
        "description": """Create a new elevation view looking at the building from a specified direction.
Elevation views show the building's exterior or interior face from a specific direction.
Use when user wants to create an elevation, facade view, or חזית.
Hebrew triggers: 'צור חזית', 'חזית חדשה', 'הוסף חזית', 'חזית צפונית/דרומית/מזרחית/מערבית'""",
        "parameters": {
            "type": "object",
            "properties": {
                "position": {
                    "type": "string",
                    "description": "Position of the elevation marker as 'X,Y' in project coordinates (cm). The marker is placed at this point looking toward the building."
                },
                "direction": {
                    "type": "string",
                    "description": "Direction the elevation looks toward. Supported: North, South, East, West. Hebrew: צפון, דרום, מזרח, מערב",
                    "enum": ["North", "South", "East", "West"]
                },
                "viewName": {
                    "type": "string",
                    "description": "Optional custom name for the elevation view."
                },
                "viewTemplate": {
                    "type": "string",
                    "description": "Optional view template to apply."
                }
            },
            "required": ["position", "direction"]
        }
    },
    {
        "name": "create3DView",
        "description": """Create a new 3D view (isometric or perspective).
3D views show the model in three dimensions.
Isometric views have parallel projection (no perspective distortion).
Perspective views have realistic perspective from a camera position.
Use when user wants to create a 3D view, isometric, perspective, or תלת מימד.
Hebrew triggers: 'צור תצוגת תלת מימד', 'תלת מימד חדש', '3D חדש', 'צור פרספקטיבה', 'איזומטרי'""",
        "parameters": {
            "type": "object",
            "properties": {
                "viewType": {
                    "type": "string",
                    "description": "Type of 3D view to create. 'Isometric' for parallel projection, 'Perspective' for camera perspective.",
                    "enum": ["Isometric", "Perspective"],
                    "default": "Isometric"
                },
                "viewName": {
                    "type": "string",
                    "description": "Optional custom name for the 3D view."
                },
                "cameraPosition": {
                    "type": "string",
                    "description": "For perspective views: Camera position as 'X,Y,Z' in cm. Required for perspective views."
                },
                "targetPosition": {
                    "type": "string",
                    "description": "For perspective views: Target point the camera looks at as 'X,Y,Z' in cm. Required for perspective views."
                },
                "viewTemplate": {
                    "type": "string",
                    "description": "Optional view template to apply."
                }
            },
            "required": []
        }
    },
    {
        "name": "createCallout",
        "description": """Create a callout view from an existing parent view.
Callouts are detail views that show an enlarged portion of a parent view.
Use when user wants to create a callout, detail, enlarged view, or פרט מוגדל.
Hebrew triggers: 'צור קריאה', 'צור פרט', 'צור callout', 'פרט מוגדל'""",
        "parameters": {
            "type": "object",
            "properties": {
                "parentViewName": {
                    "type": "string",
                    "description": "Name of the parent view to create the callout from (e.g., 'Level 1', 'Section 1')."
                },
                "minPoint": {
                    "type": "string",
                    "description": "Bottom-left corner of the callout region as 'X,Y' in view coordinates (cm)."
                },
                "maxPoint": {
                    "type": "string",
                    "description": "Top-right corner of the callout region as 'X,Y' in view coordinates (cm)."
                },
                "viewName": {
                    "type": "string",
                    "description": "Optional custom name for the callout view."
                },
                "viewTemplate": {
                    "type": "string",
                    "description": "Optional view template to apply."
                }
            },
            "required": ["parentViewName", "minPoint", "maxPoint"]
        }
    },
    {
        "name": "duplicateView",
        "description": """Duplicate an existing view with optional detailing and dependencies.
Three duplication modes:
- Duplicate: Copy view settings only, no annotations or detailing
- WithDetailing: Copy view with all 2D elements (annotations, detail lines, etc.)
- AsDependent: Create a dependent view that shares the same underlying view
Use when user wants to copy a view, duplicate, or שכפל תצוגה.
Hebrew triggers: 'שכפל תצוגה', 'העתק תצוגה', 'צור עותק של תצוגה'""",
        "parameters": {
            "type": "object",
            "properties": {
                "viewName": {
                    "type": "string",
                    "description": "Name of the view to duplicate."
                },
                "duplicateOption": {
                    "type": "string",
                    "description": "How to duplicate: 'Duplicate' (basic copy), 'WithDetailing' (include annotations), 'AsDependent' (linked view)",
                    "enum": ["Duplicate", "WithDetailing", "AsDependent"],
                    "default": "Duplicate"
                },
                "newViewName": {
                    "type": "string",
                    "description": "Optional name for the duplicated view. If not provided, Revit adds 'Copy' suffix."
                }
            },
            "required": ["viewName"]
        }
    }
]
