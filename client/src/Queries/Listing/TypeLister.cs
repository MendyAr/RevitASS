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

        /// <summary>
        /// Lists all floor types available in the project
        /// </summary>
        public string ListAllFloorTypes()
        {
            try
            {
                var floorTypes = new FilteredElementCollector(_doc)
                    .OfClass(typeof(FloorType))
                    .Cast<FloorType>()
                    .OrderBy(ft => ft.Name)
                    .ToList();

                if (floorTypes.Count == 0) return "No floor types found in the project.";

                var result = new StringBuilder();
                result.AppendLine($"=== FLOOR TYPES IN PROJECT ===");
                result.AppendLine($"Total Floor Types: {floorTypes.Count}\n");

                foreach (var ft in floorTypes)
                {
                    result.AppendLine($"  • {ft.Name} (IsFoundation: {ft.IsFoundationSlab})");
                }
                return result.ToString();
            }
            catch (Exception ex) { return $"Error listing floor types: {ex.Message}"; }
        }

        /// <summary>
        /// Lists all ceiling types available in the project
        /// </summary>
        public string ListAllCeilingTypes()
        {
            try
            {
                var ceilingTypes = new FilteredElementCollector(_doc)
                    .OfCategory(BuiltInCategory.OST_Ceilings)
                    .WhereElementIsElementType()
                    .OrderBy(ct => ct.Name)
                    .ToList();

                if (ceilingTypes.Count == 0) return "No ceiling types found in the project.";

                var result = new StringBuilder();
                result.AppendLine($"=== CEILING TYPES IN PROJECT ===");
                result.AppendLine($"Total Ceiling Types: {ceilingTypes.Count}\n");

                foreach (var ct in ceilingTypes)
                {
                    result.AppendLine($"  • {ct.Name}");
                }
                return result.ToString();
            }
            catch (Exception ex) { return $"Error listing ceiling types: {ex.Message}"; }
        }

        /// <summary>
        /// Lists all structural beam types available in the project
        /// </summary>
        public string ListAllBeamTypes()
        {
            try
            {
                var beamTypes = new FilteredElementCollector(_doc)
                    .OfClass(typeof(FamilySymbol))
                    .OfCategory(BuiltInCategory.OST_StructuralFraming)
                    .Cast<FamilySymbol>()
                    .OrderBy(fs => fs.FamilyName)
                    .ThenBy(fs => fs.Name)
                    .ToList();

                if (beamTypes.Count == 0) return "No beam types found in the project.";

                var result = new StringBuilder();
                result.AppendLine($"=== BEAM TYPES IN PROJECT ===");
                result.AppendLine($"Total Beam Types: {beamTypes.Count}\n");

                var groupedByFamily = beamTypes.GroupBy(dt => dt.FamilyName);
                foreach (var family in groupedByFamily)
                {
                    result.AppendLine($"▶ Family: {family.Key}");
                    foreach (var type in family) result.AppendLine($"  • {type.Name}");
                    result.AppendLine();
                }
                return result.ToString();
            }
            catch (Exception ex) { return $"Error listing beam types: {ex.Message}"; }
        }

        /// <summary>
        /// Lists all structural column types available in the project
        /// </summary>
        public string ListAllColumnTypes()
        {
            try
            {
                var columnTypes = new FilteredElementCollector(_doc)
                    .OfClass(typeof(FamilySymbol))
                    .OfCategory(BuiltInCategory.OST_StructuralColumns)
                    .Cast<FamilySymbol>()
                    .OrderBy(fs => fs.FamilyName)
                    .ThenBy(fs => fs.Name)
                    .ToList();

                if (columnTypes.Count == 0) return "No column types found in the project.";

                var result = new StringBuilder();
                result.AppendLine($"=== COLUMN TYPES IN PROJECT ===");
                result.AppendLine($"Total Column Types: {columnTypes.Count}\n");

                var groupedByFamily = columnTypes.GroupBy(dt => dt.FamilyName);
                foreach (var family in groupedByFamily)
                {
                    result.AppendLine($"▶ Family: {family.Key}");
                    foreach (var type in family) result.AppendLine($"  • {type.Name}");
                    result.AppendLine();
                }
                return result.ToString();
            }
            catch (Exception ex) { return $"Error listing column types: {ex.Message}"; }
        }
    }
}
