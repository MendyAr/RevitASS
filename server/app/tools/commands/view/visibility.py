"""
View visibility tools - Hide, show, isolate elements by category in the active view
"""

VIEW_VISIBILITY_TOOLS = [
    {
        "name": "hideCategories",
        "description": "Hide elements of one or more categories in the active view. Optionally filter by level to hide only elements on that specific level. Use when user wants to hide walls, floors, doors, windows, etc. Hebrew triggers: 'תסתיר קירות', 'הסתר דלתות וחלונות', 'תסתיר קירות בקומה 1', 'להסתיר את כל הרצפות', 'הסתר אלמנטים'",
        "parameters": {
            "type": "object",
            "properties": {
                "categoryNames": {
                    "type": "array",
                    "items": {"type": "string"},
                    "description": "Categories to hide. Supported: walls, floors, doors, windows, ceilings, columns, beams, rooms, furniture, roofs, stairs, railings, grids, levels. Hebrew: קירות, רצפות, דלתות, חלונות, תקרות, עמודים, קורות, חדרים, ריהוט"
                },
                "levelName": {
                    "type": "string",
                    "description": "Optional: Only hide elements on this specific level (e.g., 'Level 1', 'Ground Floor', 'קומה 1'). If not provided, hides all elements of the category in the entire view."
                }
            },
            "required": ["categoryNames"]
        }
    },
    {
        "name": "showCategories",
        "description": "Show (unhide) elements of one or more categories that were previously hidden. Optionally filter by level. Use when user wants to show/unhide walls, floors, doors, windows, etc. Hebrew triggers: 'תציג קירות', 'הצג דלתות וחלונות', 'תציג קירות בקומה 1', 'להציג את כל הרצפות', 'בטל הסתרה של קירות'",
        "parameters": {
            "type": "object",
            "properties": {
                "categoryNames": {
                    "type": "array",
                    "items": {"type": "string"},
                    "description": "Categories to show/unhide. Supported: walls, floors, doors, windows, ceilings, columns, beams, rooms, furniture, roofs, stairs, railings, grids, levels"
                },
                "levelName": {
                    "type": "string",
                    "description": "Optional: Only show elements on this specific level. If not provided, shows all elements of the category."
                }
            },
            "required": ["categoryNames"]
        }
    },
    {
        "name": "isolateCategories",
        "description": "Isolate view to show ONLY the specified categories (temporarily hides everything else). Optionally filter by level. Perfect for focusing on specific elements. Use when user wants to see ONLY walls, ONLY floors, or combinations like 'show me only structural elements'. Hebrew triggers: 'תבודד רק קירות', 'הצג רק רצפות', 'הצג רק קירות ורצפות', 'בידוד קירות', 'רק קירות', 'הצג לי רק את הרצפות'",
        "parameters": {
            "type": "object",
            "properties": {
                "categoryNames": {
                    "type": "array",
                    "items": {"type": "string"},
                    "description": "Categories to isolate (show ONLY these). Supported: walls, floors, doors, windows, ceilings, columns, beams, rooms, furniture, roofs, stairs, railings, grids, levels"
                },
                "levelName": {
                    "type": "string",
                    "description": "Optional: Only isolate elements on this specific level (e.g., 'Level 1'). If not provided, isolates elements from all levels."
                }
            },
            "required": ["categoryNames"]
        }
    },
    {
        "name": "resetView",
        "description": "Reset the view to show all elements (undo any hide/isolate operations). Returns the view to its default visibility state. Use when user wants to see everything again, reset visibility, or undo isolation. Hebrew triggers: 'תאפס תצוגה', 'הצג הכל', 'בטל הסתרה', 'אפס את התצוגה', 'הצג את כל האלמנטים', 'בטל בידוד', 'חזור לתצוגה רגילה'",
        "parameters": {
            "type": "object",
            "properties": {},
            "required": []
        }
    },
    # Element-level visibility commands (by specific element IDs)
    {
        "name": "isolateElements",
        "description": "Isolate view to show ONLY specific elements by their IDs. Hides everything else. Use after queries that return element IDs (analyzeWallOpenings, findOverlappingElements, findElementsByCategory, etc.) to focus on specific elements. Perfect for showing only walls with openings, only overlapping elements, etc. Hebrew triggers: 'בודד אלמנטים', 'הצג רק אלמנטים אלה', 'בודד רק את האלמנטים האלה', 'הצג רק את הקירות עם הפתחים'",
        "parameters": {
            "type": "object",
            "properties": {
                "elementIds": {
                    "type": "array",
                    "items": {"type": "string"},
                    "description": "Array of element IDs to isolate (e.g., ['594', '1042', '1045']). Get these IDs from query results like analyzeWallOpenings, findElementsByCategory, etc."
                }
            },
            "required": ["elementIds"]
        }
    },
    {
        "name": "hideElements",
        "description": "Hide specific elements by their IDs. All other elements remain visible. Use after queries to hide specific problematic elements, overlapping elements, etc. Hebrew triggers: 'הסתר אלמנטים', 'תסתיר את האלמנטים האלה', 'הסתר אלמנטים ספציפיים'",
        "parameters": {
            "type": "object",
            "properties": {
                "elementIds": {
                    "type": "array",
                    "items": {"type": "string"},
                    "description": "Array of element IDs to hide (e.g., ['594', '1042'])"
                }
            },
            "required": ["elementIds"]
        }
    },
    {
        "name": "showElements",
        "description": "Show (unhide) specific elements by their IDs that were previously hidden. Hebrew triggers: 'הצג אלמנטים', 'תציג את האלמנטים האלה', 'בטל הסתרה של אלמנטים'",
        "parameters": {
            "type": "object",
            "properties": {
                "elementIds": {
                    "type": "array",
                    "items": {"type": "string"},
                    "description": "Array of element IDs to show/unhide (e.g., ['594', '1042'])"
                }
            },
            "required": ["elementIds"]
        }
    },
    {
        "name": "selectElements",
        "description": "Select elements in Revit by their IDs (add to selection set / highlight). Does NOT hide other elements - just highlights the selection. Use when user asks to 'mark', 'select', 'highlight', or 'סמן' elements. Different from isolate which hides other elements. Hebrew triggers: 'סמן אלמנט', 'תסמן את הקורה', 'סמן לי את הקירות', 'בחר אלמנטים', 'תבחר את העמוד'",
        "parameters": {
            "type": "object",
            "properties": {
                "elementIds": {
                    "type": "array",
                    "items": {"type": "string"},
                    "description": "Array of element IDs to select/highlight (e.g., ['594', '1042'])"
                },
                "clearExisting": {
                    "type": "boolean",
                    "description": "Clear existing selection first before selecting new elements (default: true)"
                }
            },
            "required": ["elementIds"]
        }
    }
]
