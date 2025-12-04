"""
Project context tools - Getting comprehensive project context and selection info
"""

PROJECT_CONTEXT_TOOLS = [
    {
        "name": "getProjectContext",
        "description": "Gets comprehensive project context including project name, filename, path, all levels with elevations, all grids, and element counts by category. Use at the START of conversations or when user asks for project overview, 'tell me about this project', 'ספר לי על הפרויקט', or needs to understand the project structure.",
        "parameters": {
            "type": "object",
            "properties": {}
        }
    },
    {
        "name": "getSelectedElementsContext",
        "description": "Gets details about currently selected elements in Revit including IDs, categories, types, families, levels, key parameters, and locations. Use when user refers to 'selected elements', 'current selection', 'האלמנטים שנבחרו', or 'מה שסימנתי'. Returns up to 10 selected elements with full details.",
        "parameters": {
            "type": "object",
            "properties": {}
        }
    }
]
