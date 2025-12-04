using System;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;

namespace Structor.Queries.Listing
{
    /// <summary>
    /// Provides methods for listing element types in the project
    /// </summary>
    public class TypeLister
    {
        private readonly Document _doc;

        public TypeLister(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Lists all wall types available in the project
        /// </summary>
        public string ListAllWallTypes()
        {
            try
            {
                var wallTypes = new FilteredElementCollector(_doc)
                    .OfClass(typeof(WallType))
                    .Cast<WallType>()
                    .OrderBy(wt => wt.Name)
                    .ToList();

                if (wallTypes.Count == 0)
                {
                    return "No wall types found in the project.";
                }

                var result = new StringBuilder();
                result.AppendLine($"=== WALL TYPES IN PROJECT ===");
                result.AppendLine($"Total Wall Types: {wallTypes.Count}");
                result.AppendLine();

                // Group by wall kind
                var basicWalls = wallTypes.Where(wt => wt.Kind == WallKind.Basic).ToList();
                var curtainWalls = wallTypes.Where(wt => wt.Kind == WallKind.Curtain).ToList();
                var stackedWalls = wallTypes.Where(wt => wt.Kind == WallKind.Stacked).ToList();

                if (basicWalls.Count > 0)
                {
                    result.AppendLine($"▶ Basic Walls ({basicWalls.Count}):");
                    foreach (var wt in basicWalls)
                    {
                        var widthParam = wt.get_Parameter(BuiltInParameter.WALL_ATTR_WIDTH_PARAM);
                        string width = widthParam != null ? $" - Width: {widthParam.AsDouble() * 304.8:F0}mm" : "";
                        result.AppendLine($"  • {wt.Name}{width}");
                    }
                    result.AppendLine();
                }

                if (curtainWalls.Count > 0)
                {
                    result.AppendLine($"▶ Curtain Walls ({curtainWalls.Count}):");
                    foreach (var wt in curtainWalls)
                    {
                        result.AppendLine($"  • {wt.Name}");
                    }
                    result.AppendLine();
                }

                if (stackedWalls.Count > 0)
                {
                    result.AppendLine($"▶ Stacked Walls ({stackedWalls.Count}):");
                    foreach (var wt in stackedWalls)
                    {
                        result.AppendLine($"  • {wt.Name}");
                    }
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error listing wall types: {ex.Message}";
            }
        }

        /// <summary>
        /// Lists all door types (families) available in the project
        /// </summary>
        public string ListAllDoorTypes()
        {
            try
            {
                var doorTypes = new FilteredElementCollector(_doc)
                    .OfClass(typeof(FamilySymbol))
                    .OfCategory(BuiltInCategory.OST_Doors)
                    .Cast<FamilySymbol>()
                    .OrderBy(fs => fs.FamilyName)
                    .ThenBy(fs => fs.Name)
                    .ToList();

                if (doorTypes.Count == 0)
                {
                    return "No door types found in the project.";
                }

                var result = new StringBuilder();
                result.AppendLine($"=== DOOR TYPES IN PROJECT ===");
                result.AppendLine($"Total Door Types: {doorTypes.Count}");
                result.AppendLine();

                // Group by family
                var groupedByFamily = doorTypes.GroupBy(dt => dt.FamilyName);

                foreach (var family in groupedByFamily)
                {
                    result.AppendLine($"▶ Family: {family.Key}");
                    foreach (var type in family)
                    {
                        // Get dimensions if available
                        var widthParam = type.LookupParameter("Width") ?? type.LookupParameter("Rough Width");
                        var heightParam = type.LookupParameter("Height") ?? type.LookupParameter("Rough Height");

                        string dimensions = "";
                        if (widthParam != null && heightParam != null)
                        {
                            double width = widthParam.AsDouble() * 304.8;
                            double height = heightParam.AsDouble() * 304.8;
                            dimensions = $" ({width:F0}×{height:F0}mm)";
                        }

                        result.AppendLine($"  • {type.Name}{dimensions}");
                    }
                    result.AppendLine();
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error listing door types: {ex.Message}";
            }
        }

        /// <summary>
        /// Lists all window types (families) available in the project
        /// </summary>
        public string ListAllWindowTypes()
        {
            try
            {
                var windowTypes = new FilteredElementCollector(_doc)
                    .OfClass(typeof(FamilySymbol))
                    .OfCategory(BuiltInCategory.OST_Windows)
                    .Cast<FamilySymbol>()
                    .OrderBy(fs => fs.FamilyName)
                    .ThenBy(fs => fs.Name)
                    .ToList();

                if (windowTypes.Count == 0)
                {
                    return "No window types found in the project.";
                }

                var result = new StringBuilder();
                result.AppendLine($"=== WINDOW TYPES IN PROJECT ===");
                result.AppendLine($"Total Window Types: {windowTypes.Count}");
                result.AppendLine();

                // Group by family
                var groupedByFamily = windowTypes.GroupBy(wt => wt.FamilyName);

                foreach (var family in groupedByFamily)
                {
                    result.AppendLine($"▶ Family: {family.Key}");
                    foreach (var type in family)
                    {
                        // Get dimensions if available
                        var widthParam = type.LookupParameter("Width") ?? type.LookupParameter("Rough Width");
                        var heightParam = type.LookupParameter("Height") ?? type.LookupParameter("Rough Height");

                        string dimensions = "";
                        if (widthParam != null && heightParam != null)
                        {
                            double width = widthParam.AsDouble() * 304.8;
                            double height = heightParam.AsDouble() * 304.8;
                            dimensions = $" ({width:F0}×{height:F0}mm)";
                        }

                        result.AppendLine($"  • {type.Name}{dimensions}");
                    }
                    result.AppendLine();
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error listing window types: {ex.Message}";
            }
        }
    }
}
