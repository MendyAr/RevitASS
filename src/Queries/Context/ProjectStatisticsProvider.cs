using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;

namespace Structor.Queries.Context
{
    /// <summary>
    /// Provides statistical information about the Revit project
    /// </summary>
    public class ProjectStatisticsProvider
    {
        private readonly Document _doc;

        public ProjectStatisticsProvider(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Gets overall statistics about the Revit project
        /// </summary>
        public string GetProjectStatistics(bool includeByLevel = false)
        {
            try
            {
                var result = new StringBuilder();
                result.AppendLine($"=== PROJECT STATISTICS ===");
                result.AppendLine($"Project: {_doc.Title}");
                result.AppendLine();

                var categoriesToCount = new Dictionary<BuiltInCategory, string>
                {
                    { BuiltInCategory.OST_Walls, "Walls" },
                    { BuiltInCategory.OST_Doors, "Doors" },
                    { BuiltInCategory.OST_Windows, "Windows" },
                    { BuiltInCategory.OST_Floors, "Floors" },
                    { BuiltInCategory.OST_Ceilings, "Ceilings" },
                    { BuiltInCategory.OST_Roofs, "Roofs" },
                    { BuiltInCategory.OST_Rooms, "Rooms" },
                    { BuiltInCategory.OST_StructuralColumns, "Structural Columns" },
                    { BuiltInCategory.OST_StructuralFraming, "Structural Framing (Beams)" },
                    { BuiltInCategory.OST_StructuralFoundation, "Structural Foundations" },
                    { BuiltInCategory.OST_Stairs, "Stairs" },
                    { BuiltInCategory.OST_Railings, "Railings" },
                    { BuiltInCategory.OST_Furniture, "Furniture" },
                    { BuiltInCategory.OST_Planting, "Planting" },
                    { BuiltInCategory.OST_Parking, "Parking" }
                };

                result.AppendLine("ELEMENT COUNTS:");

                int totalElements = 0;
                foreach (var kvp in categoriesToCount)
                {
                    try
                    {
                        var count = new FilteredElementCollector(_doc)
                            .OfCategory(kvp.Key)
                            .WhereElementIsNotElementType()
                            .GetElementCount();

                        if (count > 0)
                        {
                            result.AppendLine($"  • {kvp.Value}: {count}");
                            totalElements += count;
                        }
                    }
                    catch
                    {
                        // Category might not exist
                    }
                }

                result.AppendLine();
                result.AppendLine($"Total Counted Elements: {totalElements}");

                var levels = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Level))
                    .Cast<Level>()
                    .OrderBy(l => l.Elevation)
                    .ToList();

                result.AppendLine();
                result.AppendLine($"LEVELS: {levels.Count}");
                foreach (var level in levels)
                {
                    double elevationM = level.Elevation * 0.3048;
                    result.AppendLine($"  • {level.Name} ({elevationM:F2}m)");
                }

                var grids = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Grid))
                    .GetElementCount();

                result.AppendLine();
                result.AppendLine($"GRIDS: {grids}");

                if (includeByLevel && levels.Count > 0)
                {
                    result.AppendLine();
                    result.AppendLine("BREAKDOWN BY LEVEL:");

                    foreach (var level in levels)
                    {
                        result.AppendLine();
                        result.AppendLine($"▶ {level.Name}:");

                        foreach (var kvp in categoriesToCount)
                        {
                            try
                            {
                                var count = new FilteredElementCollector(_doc)
                                    .OfCategory(kvp.Key)
                                    .WhereElementIsNotElementType()
                                    .WherePasses(new ElementLevelFilter(level.Id))
                                    .GetElementCount();

                                if (count > 0)
                                {
                                    result.AppendLine($"    {kvp.Value}: {count}");
                                }
                            }
                            catch
                            {
                                // Category might not support level filter
                            }
                        }
                    }
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error getting project statistics: {ex.Message}";
            }
        }
    }
}
