"""
View graphics tools - V/G overrides for categories and elements
"""

VIEW_GRAPHICS_TOOLS = [
    {
        "name": "setCategoryOverrides",
        "description": """Set Visibility/Graphics (V/G) overrides for a category in the active view.
Controls how a category appears: line color, line weight, line pattern, fill color, fill pattern, transparency, halftone, etc.
Use when user wants to change how a category looks, set category color, or שנה צבע קטגוריה.
Hebrew triggers: 'שנה צבע קטגוריה', 'הגדר צבע קירות', 'שנה עובי קו', 'הפעל חצי טון'""",
        "parameters": {
            "type": "object",
            "properties": {
                "categoryName": {
                    "type": "string",
                    "description": "Category to override. Supported: walls, floors, doors, windows, ceilings, columns, beams, rooms, furniture, roofs, stairs, railings, grids, levels. Hebrew: קירות, רצפות, דלתות, חלונות"
                },
                "projectionLineColor": {
                    "type": "string",
                    "description": "Projection line color as RGB values (e.g., '255,0,0' for red, '0,255,0' for green, '0,0,255' for blue)"
                },
                "projectionLineWeight": {
                    "type": "integer",
                    "description": "Projection line weight (1-16). Higher numbers = thicker lines."
                },
                "projectionLinePattern": {
                    "type": "string",
                    "description": "Projection line pattern name (e.g., 'Solid', 'Dash', 'Hidden'). Use pattern names from your project."
                },
                "surfaceForegroundColor": {
                    "type": "string",
                    "description": "Surface foreground (fill) color as RGB (e.g., '128,128,128' for gray)"
                },
                "surfaceBackgroundColor": {
                    "type": "string",
                    "description": "Surface background color as RGB"
                },
                "surfaceTransparency": {
                    "type": "integer",
                    "description": "Surface transparency (0-100). 0 = opaque, 100 = fully transparent."
                },
                "cutLineColor": {
                    "type": "string",
                    "description": "Cut line color as RGB (for elements cut by the view plane)"
                },
                "cutLineWeight": {
                    "type": "integer",
                    "description": "Cut line weight (1-16)"
                },
                "halftone": {
                    "type": "boolean",
                    "description": "Apply halftone to the category (grayed out appearance)"
                },
                "visible": {
                    "type": "boolean",
                    "description": "Category visibility. Set to false to hide the category via V/G."
                },
                "viewName": {
                    "type": "string",
                    "description": "Optional: Apply to specific view by name. If not provided, applies to active view."
                }
            },
            "required": ["categoryName"]
        }
    },
    {
        "name": "setElementOverrides",
        "description": """Set graphic overrides for specific elements in the active view.
Unlike category overrides, this affects only the specified elements.
Use when user wants to highlight specific elements, change color of specific walls, or שנה צבע אלמנט.
Hebrew triggers: 'שנה צבע אלמנט', 'הדגש אלמנטים', 'צבע את הקיר הזה'""",
        "parameters": {
            "type": "object",
            "properties": {
                "elementIds": {
                    "type": "array",
                    "items": {"type": "string"},
                    "description": "Array of element IDs to override (e.g., ['12345', '12346']). Get IDs from query results."
                },
                "projectionLineColor": {
                    "type": "string",
                    "description": "Projection line color as RGB values (e.g., '255,0,0' for red)"
                },
                "projectionLineWeight": {
                    "type": "integer",
                    "description": "Projection line weight (1-16)"
                },
                "surfaceForegroundColor": {
                    "type": "string",
                    "description": "Surface foreground (fill) color as RGB"
                },
                "surfaceBackgroundColor": {
                    "type": "string",
                    "description": "Surface background color as RGB"
                },
                "surfaceTransparency": {
                    "type": "integer",
                    "description": "Surface transparency (0-100)"
                },
                "halftone": {
                    "type": "boolean",
                    "description": "Apply halftone (grayed out appearance)"
                },
                "clearOverrides": {
                    "type": "boolean",
                    "description": "If true, removes all overrides from the elements instead of setting new ones. Default: false"
                },
                "viewName": {
                    "type": "string",
                    "description": "Optional: Apply to specific view by name. If not provided, applies to active view."
                }
            },
            "required": ["elementIds"]
        }
    }
]
