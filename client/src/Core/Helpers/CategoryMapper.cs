using Autodesk.Revit.DB;

namespace Structor.Core.Helpers
{
    /// <summary>
    /// Maps category names (English and Hebrew) to Revit BuiltInCategory
    /// </summary>
    public static class CategoryMapper
    {
        /// <summary>
        /// Map category name string to BuiltInCategory
        /// Supports both English and Hebrew category names
        /// </summary>
        public static BuiltInCategory? GetBuiltInCategory(string categoryName)
        {
            if (string.IsNullOrEmpty(categoryName))
                return null;

            switch (categoryName.ToLower())
            {
                // Walls
                case "walls":
                case "wall":
                case "קירות":
                case "קיר":
                    return BuiltInCategory.OST_Walls;

                // Doors
                case "doors":
                case "door":
                case "דלתות":
                case "דלת":
                    return BuiltInCategory.OST_Doors;

                // Windows
                case "windows":
                case "window":
                case "חלונות":
                case "חלון":
                    return BuiltInCategory.OST_Windows;

                // Floors
                case "floors":
                case "floor":
                case "רצפות":
                case "רצפה":
                    return BuiltInCategory.OST_Floors;

                // Rooms
                case "rooms":
                case "room":
                case "חדרים":
                case "חדר":
                    return BuiltInCategory.OST_Rooms;

                // Structural Columns
                case "structural columns":
                case "columns":
                case "column":
                case "עמודים":
                case "עמוד":
                    return BuiltInCategory.OST_StructuralColumns;

                // Structural Framing (Beams)
                case "structural framing":
                case "beams":
                case "beam":
                case "קורות":
                case "קורה":
                    return BuiltInCategory.OST_StructuralFraming;

                // Ceilings
                case "ceilings":
                case "ceiling":
                case "תקרות":
                case "תקרה":
                    return BuiltInCategory.OST_Ceilings;

                // Furniture
                case "furniture":
                case "ריהוט":
                    return BuiltInCategory.OST_Furniture;

                // Roofs
                case "roofs":
                case "roof":
                case "גגות":
                case "גג":
                    return BuiltInCategory.OST_Roofs;

                // Stairs
                case "stairs":
                case "stair":
                case "מדרגות":
                    return BuiltInCategory.OST_Stairs;

                // Railings
                case "railings":
                case "railing":
                case "מעקות":
                case "מעקה":
                    return BuiltInCategory.OST_Railings;

                // Grids
                case "grids":
                case "grid":
                case "צירים":
                case "ציר":
                    return BuiltInCategory.OST_Grids;

                // Levels
                case "levels":
                case "level":
                case "קומות":
                case "קומה":
                    return BuiltInCategory.OST_Levels;

                // Wall Openings (rectangular openings in straight walls)
                case "openings":
                case "opening":
                case "wall openings":
                case "wall opening":
                case "פתחים":
                case "פתח":
                    return BuiltInCategory.OST_SWallRectOpening;

                // Arc Wall Openings (rectangular openings in curved walls)
                case "arc openings":
                case "arc wall openings":
                case "curved wall openings":
                    return BuiltInCategory.OST_ArcWallRectOpening;

                // Shaft Openings
                case "shaft openings":
                case "shaft":
                case "shafts":
                case "פירים":
                case "פיר":
                    return BuiltInCategory.OST_ShaftOpening;

                default:
                    return null;
            }
        }

        /// <summary>
        /// Get supported category names for error messages
        /// </summary>
        public static string GetSupportedCategoriesMessage()
        {
            return "Supported categories: Walls, Doors, Windows, Floors, Rooms, " +
                   "Structural Columns, Structural Framing (Beams), Ceilings, Furniture, " +
                   "Roofs, Stairs, Railings, Grids, Levels, Openings, Shaft Openings";
        }

        /// <summary>
        /// Check if a wall is structural based on parameters and type name
        /// </summary>
        public static bool IsStructuralWall(Wall wall)
        {
            if (wall == null) return false;

            // Check WALL_STRUCTURAL_SIGNIFICANT parameter
            Parameter structuralParam = wall.get_Parameter(BuiltInParameter.WALL_STRUCTURAL_SIGNIFICANT);
            if (structuralParam != null && structuralParam.AsInteger() == 1)
                return true;

            // Check wall function
            WallType wallType = wall.WallType;
            if (wallType != null)
            {
                Parameter functionParam = wallType.get_Parameter(BuiltInParameter.FUNCTION_PARAM);
                if (functionParam != null)
                {
                    int functionValue = functionParam.AsInteger();
                    // WallFunction.Structural = 1
                    if (functionValue == 1)
                        return true;
                }

                // Check type name for keywords
                string typeName = wallType.Name.ToLower();
                if (typeName.Contains("בטון") || typeName.Contains("concrete") ||
                    typeName.Contains("structural") || typeName.Contains("קונסטרוקטיבי"))
                    return true;
            }

            return false;
        }
    }
}
