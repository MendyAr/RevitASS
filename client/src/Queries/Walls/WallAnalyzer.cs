using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;

namespace Structor.Queries.Walls
{
    /// <summary>
    /// Provides methods for analyzing walls by type (structural vs architectural)
    /// </summary>
    public class WallAnalyzer
    {
        private readonly Document _doc;

        public WallAnalyzer(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Gets walls filtered by function type (architectural vs structural)
        /// </summary>
        public string GetWallsByType(string wallFunction, string levelName = null, bool includeDetails = true)
        {
            try
            {
                // Get all walls
                FilteredElementCollector collector = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Wall));

                // Filter by level if specified
                if (!string.IsNullOrEmpty(levelName))
                {
                    var level = FindLevelByName(levelName);
                    if (level != null)
                    {
                        collector = collector.WherePasses(new ElementLevelFilter(level.Id));
                    }
                }

                var allWalls = collector.Cast<Wall>().ToList();

                if (allWalls.Count == 0)
                {
                    return levelName != null
                        ? $"No walls found on level '{levelName}'."
                        : "No walls found in the project.";
                }

                // Categorize walls by function
                var architecturalWalls = new List<Wall>();
                var structuralWalls = new List<Wall>();

                foreach (var wall in allWalls)
                {
                    bool isStructural = IsStructuralWall(wall);
                    if (isStructural)
                        structuralWalls.Add(wall);
                    else
                        architecturalWalls.Add(wall);
                }

                var result = new StringBuilder();
                string levelInfo = levelName != null ? $" on level '{levelName}'" : "";

                // Filter based on requested type
                List<Wall> wallsToShow;
                switch (wallFunction.ToLower())
                {
                    case "architectural":
                        wallsToShow = architecturalWalls;
                        result.AppendLine($"=== ARCHITECTURAL WALLS{levelInfo} ===");
                        result.AppendLine($"Total Architectural Walls: {architecturalWalls.Count}");
                        break;

                    case "structural":
                        wallsToShow = structuralWalls;
                        result.AppendLine($"=== STRUCTURAL WALLS{levelInfo} ===");
                        result.AppendLine($"Total Structural Walls: {structuralWalls.Count}");
                        break;

                    default: // "all"
                        wallsToShow = allWalls;
                        result.AppendLine($"=== ALL WALLS{levelInfo} ===");
                        result.AppendLine($"Total Walls: {allWalls.Count}");
                        result.AppendLine($"  - Architectural (non-structural): {architecturalWalls.Count}");
                        result.AppendLine($"  - Structural (load-bearing): {structuralWalls.Count}");
                        break;
                }

                result.AppendLine();

                if (includeDetails && wallsToShow.Count > 0)
                {
                    // Group by wall type
                    var wallsByType = wallsToShow
                        .GroupBy(w => GetWallTypeName(w))
                        .OrderByDescending(g => g.Count())
                        .ToList();

                    result.AppendLine("BREAKDOWN BY WALL TYPE:");
                    result.AppendLine();

                    foreach (var typeGroup in wallsByType)
                    {
                        var firstWall = typeGroup.First();
                        bool isStructural = IsStructuralWall(firstWall);
                        string functionLabel = isStructural ? "[STRUCTURAL]" : "[ARCHITECTURAL]";

                        result.AppendLine($"▶ {typeGroup.Key} {functionLabel}");
                        result.AppendLine($"  Count: {typeGroup.Count()}");

                        // Calculate total length
                        double totalLength = 0;
                        foreach (var wall in typeGroup)
                        {
                            if (wall.Location is LocationCurve lc)
                            {
                                totalLength += lc.Curve.Length;
                            }
                        }
                        result.AppendLine($"  Total Length: {totalLength * 0.3048:F2} m ({totalLength:F2} ft)");

                        // Get sample IDs (first 5)
                        var sampleIds = typeGroup.Take(5).Select(w => w.Id.Value.ToString());
                        result.AppendLine($"  Sample IDs: {string.Join(", ", sampleIds)}");

                        result.AppendLine();
                    }
                }

                // Summary
                result.AppendLine("=== SUMMARY ===");
                if (wallFunction.ToLower() == "all")
                {
                    result.AppendLine($"Use 'architectural' to get only non-structural walls ({architecturalWalls.Count})");
                    result.AppendLine($"Use 'structural' to get only load-bearing walls ({structuralWalls.Count})");
                }
                else
                {
                    result.AppendLine($"Showing {wallsToShow.Count} {wallFunction} walls");
                    result.AppendLine($"(Other type: {(wallFunction.ToLower() == "architectural" ? structuralWalls.Count + " structural" : architecturalWalls.Count + " architectural")})");
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error getting walls by type: {ex.Message}";
            }
        }

        /// <summary>
        /// Determines if a wall is structural
        /// </summary>
        public bool IsStructuralWall(Wall wall)
        {
            try
            {
                // Method 1: Check the Structural parameter
                var structuralParam = wall.get_Parameter(BuiltInParameter.WALL_STRUCTURAL_SIGNIFICANT);
                if (structuralParam != null && structuralParam.HasValue)
                {
                    return structuralParam.AsInteger() == 1;
                }

                // Method 2: Check wall type's Function parameter
                var wallType = _doc.GetElement(wall.GetTypeId()) as WallType;
                if (wallType != null)
                {
                    var functionParam = wallType.get_Parameter(BuiltInParameter.FUNCTION_PARAM);
                    if (functionParam != null && functionParam.HasValue)
                    {
                        int function = functionParam.AsInteger();
                        if (function == 2 || function == 3) // Foundation or Retaining
                            return true;
                    }

                    // Method 3: Check if wall type name contains structural keywords
                    string typeName = wallType.Name.ToLower();
                    if (typeName.Contains("בטון") || typeName.Contains("concrete") ||
                        typeName.Contains("structural") || typeName.Contains("קונסטרוקטי") ||
                        typeName.Contains("bearing") || typeName.Contains("נושא") ||
                        typeName.Contains("foundation") || typeName.Contains("יסוד") ||
                        typeName.Contains("retaining") || typeName.Contains("תומכ"))
                    {
                        return true;
                    }
                }

                // Method 4: Check Structural Usage parameter
                var structUsageParam = wall.get_Parameter(BuiltInParameter.WALL_STRUCTURAL_USAGE_PARAM);
                if (structUsageParam != null && structUsageParam.HasValue)
                {
                    int usage = structUsageParam.AsInteger();
                    return usage > 0;
                }

                return false;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Gets the type name of a wall
        /// </summary>
        public string GetWallTypeName(Wall wall)
        {
            try
            {
                var wallType = _doc.GetElement(wall.GetTypeId()) as WallType;
                return wallType?.Name ?? "Unknown Type";
            }
            catch
            {
                return "Unknown Type";
            }
        }

        private Level FindLevelByName(string levelName)
        {
            return new FilteredElementCollector(_doc)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .FirstOrDefault(l => l.Name.Equals(levelName, StringComparison.OrdinalIgnoreCase));
        }
    }
}
