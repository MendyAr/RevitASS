using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;

namespace Structor.Queries.Spatial
{
    /// <summary>
    /// Provides methods for calculating element volumes
    /// </summary>
    public class VolumeCalculator
    {
        private readonly Document _doc;

        public VolumeCalculator(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Calculates the total volume of elements by category
        /// Supports: Columns, Floors, Walls, Beams (Structural Framing)
        /// </summary>
        public string CalculateElementVolume(string categoryName, string levelName = null, string wallFunction = null, bool includeDetails = true)
        {
            try
            {
                var result = new StringBuilder();
                string levelInfo = !string.IsNullOrEmpty(levelName) ? $" on level '{levelName}'" : "";

                // Normalize category name
                BuiltInCategory builtInCategory;
                string displayCategoryName;

                switch (categoryName.ToLower())
                {
                    case "columns":
                    case "structural columns":
                    case "עמודים":
                        builtInCategory = BuiltInCategory.OST_StructuralColumns;
                        displayCategoryName = "Structural Columns (עמודים)";
                        break;

                    case "floors":
                    case "רצפות":
                        builtInCategory = BuiltInCategory.OST_Floors;
                        displayCategoryName = "Floors (רצפות)";
                        break;

                    case "walls":
                    case "קירות":
                        builtInCategory = BuiltInCategory.OST_Walls;
                        displayCategoryName = "Walls (קירות)";
                        break;

                    case "beams":
                    case "structural framing":
                    case "קורות":
                        builtInCategory = BuiltInCategory.OST_StructuralFraming;
                        displayCategoryName = "Structural Framing/Beams (קורות)";
                        break;

                    default:
                        return $"Error: Unsupported category '{categoryName}'. Supported categories: Columns, Floors, Walls, Beams/Structural Framing";
                }

                result.AppendLine($"=== VOLUME CALCULATION: {displayCategoryName}{levelInfo} ===");
                result.AppendLine();

                // Build collector
                FilteredElementCollector collector = new FilteredElementCollector(_doc)
                    .OfCategory(builtInCategory)
                    .WhereElementIsNotElementType();

                // Filter by level if specified
                if (!string.IsNullOrEmpty(levelName))
                {
                    var level = FindLevelByName(levelName);
                    if (level == null)
                    {
                        return $"Error: Level '{levelName}' not found. Available levels: {GetAvailableLevelNames()}";
                    }
                    collector = collector.WherePasses(new ElementLevelFilter(level.Id));
                }

                var elements = collector.ToElements().ToList();

                if (elements.Count == 0)
                {
                    return $"No {displayCategoryName} found{levelInfo}.";
                }

                // For walls, filter by function type if specified
                if (builtInCategory == BuiltInCategory.OST_Walls && !string.IsNullOrEmpty(wallFunction))
                {
                    var filteredWalls = new List<Element>();
                    foreach (var elem in elements)
                    {
                        if (elem is Wall wall)
                        {
                            bool isStructural = IsStructuralWall(wall);
                            bool include = wallFunction.ToLower() switch
                            {
                                "structural" => isStructural,
                                "architectural" => !isStructural,
                                _ => true // "all" or unspecified
                            };
                            if (include)
                                filteredWalls.Add(elem);
                        }
                    }
                    elements = filteredWalls;

                    if (elements.Count == 0)
                    {
                        return $"No {wallFunction} walls found{levelInfo}.";
                    }

                    result.AppendLine($"Filter: {wallFunction} walls only");
                    result.AppendLine();
                }

                // Calculate volumes
                double totalVolumeCubicFeet = 0;
                int elementsWithVolume = 0;
                int elementsWithoutVolume = 0;
                var volumeByType = new Dictionary<string, (double volume, int count)>();

                foreach (var elem in elements)
                {
                    double elementVolume = GetElementVolume(elem);

                    if (elementVolume > 0)
                    {
                        totalVolumeCubicFeet += elementVolume;
                        elementsWithVolume++;

                        // Group by type
                        string typeName = GetElementTypeName(elem);
                        if (volumeByType.ContainsKey(typeName))
                        {
                            var (vol, cnt) = volumeByType[typeName];
                            volumeByType[typeName] = (vol + elementVolume, cnt + 1);
                        }
                        else
                        {
                            volumeByType[typeName] = (elementVolume, 1);
                        }
                    }
                    else
                    {
                        elementsWithoutVolume++;
                    }
                }

                // Convert to metric
                double totalVolumeCubicMeters = totalVolumeCubicFeet * 0.0283168;

                result.AppendLine("=== SUMMARY ===");
                result.AppendLine($"Total Elements: {elements.Count}");
                result.AppendLine($"Elements with Volume Data: {elementsWithVolume}");
                if (elementsWithoutVolume > 0)
                {
                    result.AppendLine($"Elements without Volume Data: {elementsWithoutVolume}");
                }
                result.AppendLine();
                result.AppendLine($"TOTAL VOLUME: {totalVolumeCubicMeters:F3} m³ ({totalVolumeCubicFeet:F2} ft³)");
                result.AppendLine();

                // Detailed breakdown by type
                if (includeDetails && volumeByType.Count > 0)
                {
                    result.AppendLine("=== BREAKDOWN BY TYPE ===");
                    result.AppendLine();

                    foreach (var kvp in volumeByType.OrderByDescending(x => x.Value.volume))
                    {
                        double typeVolumeCubicMeters = kvp.Value.volume * 0.0283168;
                        double percentage = (kvp.Value.volume / totalVolumeCubicFeet) * 100;

                        result.AppendLine($"▶ {kvp.Key}");
                        result.AppendLine($"  Count: {kvp.Value.count}");
                        result.AppendLine($"  Volume: {typeVolumeCubicMeters:F3} m³ ({percentage:F1}%)");
                        result.AppendLine();
                    }
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error calculating volume: {ex.Message}";
            }
        }

        /// <summary>
        /// Gets the volume of an element from its Volume parameter or geometry
        /// </summary>
        public double GetElementVolume(Element element)
        {
            try
            {
                // Method 1: Try to get Volume parameter directly
                var volumeParam = element.LookupParameter("Volume");
                if (volumeParam != null && volumeParam.HasValue)
                {
                    return volumeParam.AsDouble(); // Returns in cubic feet
                }

                // Method 2: Try built-in parameter
                var builtInVolumeParam = element.get_Parameter(BuiltInParameter.HOST_VOLUME_COMPUTED);
                if (builtInVolumeParam != null && builtInVolumeParam.HasValue)
                {
                    return builtInVolumeParam.AsDouble();
                }

                // Method 3: Calculate from geometry
                var geomOptions = new Options();
                geomOptions.ComputeReferences = false;
                geomOptions.DetailLevel = ViewDetailLevel.Coarse;

                var geomElem = element.get_Geometry(geomOptions);
                if (geomElem != null)
                {
                    double totalVolume = 0;
                    foreach (var geomObj in geomElem)
                    {
                        if (geomObj is Solid solid && solid.Volume > 0)
                        {
                            totalVolume += solid.Volume;
                        }
                        else if (geomObj is GeometryInstance geomInst)
                        {
                            var instanceGeom = geomInst.GetInstanceGeometry();
                            foreach (var instGeomObj in instanceGeom)
                            {
                                if (instGeomObj is Solid instSolid && instSolid.Volume > 0)
                                {
                                    totalVolume += instSolid.Volume;
                                }
                            }
                        }
                    }
                    if (totalVolume > 0)
                        return totalVolume;
                }

                return 0;
            }
            catch
            {
                return 0;
            }
        }

        private string GetElementTypeName(Element element)
        {
            try
            {
                var typeId = element.GetTypeId();
                if (typeId != null && typeId != ElementId.InvalidElementId)
                {
                    var typeElem = _doc.GetElement(typeId);
                    if (typeElem != null)
                        return typeElem.Name;
                }

                if (element is FamilyInstance fi && fi.Symbol != null)
                {
                    return $"{fi.Symbol.FamilyName}: {fi.Symbol.Name}";
                }

                return element.Name ?? "Unknown Type";
            }
            catch
            {
                return "Unknown Type";
            }
        }

        private bool IsStructuralWall(Wall wall)
        {
            try
            {
                var structuralParam = wall.get_Parameter(BuiltInParameter.WALL_STRUCTURAL_SIGNIFICANT);
                if (structuralParam != null && structuralParam.HasValue)
                {
                    return structuralParam.AsInteger() == 1;
                }

                var structUsageParam = wall.get_Parameter(BuiltInParameter.WALL_STRUCTURAL_USAGE_PARAM);
                if (structUsageParam != null && structUsageParam.HasValue)
                {
                    return structUsageParam.AsInteger() > 0;
                }

                return false;
            }
            catch
            {
                return false;
            }
        }

        private Level FindLevelByName(string levelName)
        {
            return new FilteredElementCollector(_doc)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .FirstOrDefault(l => l.Name.Equals(levelName, StringComparison.OrdinalIgnoreCase));
        }

        private string GetAvailableLevelNames()
        {
            try
            {
                var levels = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Level))
                    .Cast<Level>()
                    .OrderBy(l => l.Elevation)
                    .Select(l => l.Name);

                return string.Join(", ", levels);
            }
            catch
            {
                return "Unable to get levels";
            }
        }
    }
}
