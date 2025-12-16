using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Autodesk.Revit.DB;

namespace Structor.Queries.Walls
{
    /// <summary>
    /// Provides wall geometry information with grid intersection positions
    /// </summary>
    public class WallGeometryProvider
    {
        private readonly Document _doc;
        private readonly IReadOnlyList<Grid> _grids;

        public WallGeometryProvider(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
            _grids = new FilteredElementCollector(_doc)
                .OfClass(typeof(Grid))
                .Cast<Grid>()
                .ToList();
        }

        /// <summary>
        /// Gets walls with their positions as grid intersections.
        /// If levelName is null/empty, returns walls from ALL levels grouped by level.
        /// Supports fuzzy level name matching (e.g., "קומה 2" matches "Level 2").
        /// </summary>
        public string GetWallsWithGeometry(string levelName = null, string wallFunction = "all")
        {
            try
            {
                // Get all levels for reference
                var allLevels = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Level))
                    .Cast<Level>()
                    .OrderBy(l => l.Elevation)
                    .ToList();

                if (allLevels.Count == 0)
                    return "Error: No levels found in project";

                List<Wall> walls;
                string headerText;

                if (string.IsNullOrEmpty(levelName))
                {
                    // No level specified - get walls from ALL levels
                    walls = new FilteredElementCollector(_doc)
                        .OfClass(typeof(Wall))
                        .Cast<Wall>()
                        .ToList();
                    headerText = "ALL LEVELS";
                }
                else
                {
                    // Try to find the level (with fuzzy matching)
                    var level = FindLevelByName(levelName);

                    if (level == null)
                    {
                        // Level not found - show available levels
                        var availableLevels = string.Join(", ", allLevels.Select(l => $"'{l.Name}'"));
                        return $"Error: Level '{levelName}' not found. Available levels: {availableLevels}";
                    }

                    walls = new FilteredElementCollector(_doc)
                        .OfClass(typeof(Wall))
                        .WherePasses(new ElementLevelFilter(level.Id))
                        .Cast<Wall>()
                        .ToList();
                    headerText = level.Name;
                }

                // Filter by wall function if specified
                if (!string.IsNullOrEmpty(wallFunction) && wallFunction.ToLower() != "all")
                {
                    bool wantStructural = wallFunction.ToLower() == "structural";
                    walls = walls.Where(w => IsStructuralWall(w) == wantStructural).ToList();
                }

                if (walls.Count == 0)
                {
                    if (string.IsNullOrEmpty(levelName))
                        return "No walls found in the project";
                    return $"No walls found on level '{levelName}'";
                }

                var result = new StringBuilder();
                result.AppendLine($"=== WALLS ON {headerText} ===");
                result.AppendLine($"Total: {walls.Count} walls");
                result.AppendLine();

                if (string.IsNullOrEmpty(levelName))
                {
                    // Show walls grouped by level
                    foreach (var levelGroup in walls.GroupBy(w => _doc.GetElement(w.LevelId) as Level)
                                                    .OrderBy(g => g.Key?.Elevation ?? 0))
                    {
                        var lvl = levelGroup.Key;
                        result.AppendLine($"--- {lvl?.Name ?? "Unknown Level"} ({levelGroup.Count()} walls) ---");

                        foreach (var wall in levelGroup)
                        {
                            AppendWallInfo(result, wall);
                        }
                        result.AppendLine();
                    }
                }
                else
                {
                    // Show walls for single level
                    foreach (var wall in walls)
                    {
                        AppendWallInfo(result, wall);
                    }
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error: {ex.Message}";
            }
        }

        /// <summary>
        /// Appends wall information to the result
        /// </summary>
        private void AppendWallInfo(StringBuilder result, Wall wall)
        {
            if (wall.Location is LocationCurve lc)
            {
                var curve = lc.Curve;
                var startPoint = curve.GetEndPoint(0);
                var endPoint = curve.GetEndPoint(1);

                string startGrid = GetNearestGridIntersection(startPoint);
                string endGrid = GetNearestGridIntersection(endPoint);

                var wallType = _doc.GetElement(wall.GetTypeId()) as WallType;
                bool isStructural = IsStructuralWall(wall);
                double lengthMm = curve.Length * 304.8;

                result.AppendLine($"Wall ID: {wall.Id.Value}");
                result.AppendLine($"  From: {startGrid}");
                result.AppendLine($"  To: {endGrid}");
                result.AppendLine($"  Length: {lengthMm:F0}mm");
                result.AppendLine($"  Type: {wallType?.Name ?? "Unknown"}");
                result.AppendLine($"  Function: {(isStructural ? "Structural" : "Architectural")}");
                result.AppendLine();
            }
        }

        /// <summary>
        /// Converts an XYZ point to the nearest grid intersection notation (e.g., "A1")
        /// </summary>
        private string GetNearestGridIntersection(XYZ point)
        {
            if (_grids.Count == 0)
                return $"({point.X * 304.8:F0}, {point.Y * 304.8:F0})mm";

            // Find the two nearest grids (one vertical, one horizontal)
            Grid nearestVertical = null;
            Grid nearestHorizontal = null;
            double minVertDist = double.MaxValue;
            double minHorizDist = double.MaxValue;

            foreach (var grid in _grids)
            {
                var curve = grid.Curve;
                var dir = (curve.GetEndPoint(1) - curve.GetEndPoint(0)).Normalize();

                // Project point onto grid curve
                var param = curve.Project(point);
                if (param == null) continue;

                double dist = point.DistanceTo(param.XYZPoint);

                // Determine if grid is vertical (runs along Y) or horizontal (runs along X)
                bool isVertical = Math.Abs(dir.Y) > Math.Abs(dir.X);

                if (isVertical && dist < minVertDist)
                {
                    minVertDist = dist;
                    nearestVertical = grid;
                }
                else if (!isVertical && dist < minHorizDist)
                {
                    minHorizDist = dist;
                    nearestHorizontal = grid;
                }
            }

            // Return as "A1" format if both grids found
            if (nearestVertical != null && nearestHorizontal != null)
            {
                return $"{nearestVertical.Name}{nearestHorizontal.Name}";
            }
            else if (nearestVertical != null)
            {
                return $"Grid {nearestVertical.Name}";
            }
            else if (nearestHorizontal != null)
            {
                return $"Grid {nearestHorizontal.Name}";
            }

            // Fallback: return coordinates
            return $"({point.X * 304.8:F0}, {point.Y * 304.8:F0})mm";
        }

        /// <summary>
        /// Determines if a wall is structural
        /// </summary>
        private bool IsStructuralWall(Wall wall)
        {
            try
            {
                var param = wall.get_Parameter(BuiltInParameter.WALL_STRUCTURAL_SIGNIFICANT);
                return param != null && param.HasValue && param.AsInteger() == 1;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Finds a level by name with fuzzy matching support.
        /// Matching priority: exact match → contains match → number extraction match
        /// </summary>
        private Level FindLevelByName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;

            var levels = new FilteredElementCollector(_doc)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .ToList();

            // 1. Exact match first (case-insensitive)
            var exactMatch = levels.FirstOrDefault(l =>
                l.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (exactMatch != null)
                return exactMatch;

            // 2. Contains match (for partial names like "2" matching "Level 2")
            var containsMatch = levels.FirstOrDefault(l =>
                l.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf(l.Name, StringComparison.OrdinalIgnoreCase) >= 0);
            if (containsMatch != null)
                return containsMatch;

            // 3. Number extraction match (for "קומה 2" matching "Level 2")
            var numberInInput = ExtractNumber(name);
            if (numberInInput.HasValue)
            {
                var numberMatch = levels.FirstOrDefault(l =>
                    ExtractNumber(l.Name) == numberInInput.Value);
                if (numberMatch != null)
                    return numberMatch;
            }

            return null;
        }

        /// <summary>
        /// Extracts the first number from a string
        /// </summary>
        private int? ExtractNumber(string text)
        {
            if (string.IsNullOrEmpty(text))
                return null;

            var match = Regex.Match(text, @"\d+");
            if (match.Success && int.TryParse(match.Value, out int number))
                return number;
            return null;
        }
    }
}
