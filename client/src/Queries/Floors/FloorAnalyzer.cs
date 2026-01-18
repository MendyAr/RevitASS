using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;

namespace Structor.Queries.Floors
{
    /// <summary>
    /// Provides methods for analyzing floors by level
    /// </summary>
    public class FloorAnalyzer
    {
        private readonly Document _doc;

        public FloorAnalyzer(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Gets detailed floor information for a specific level,
        /// distinguishing between single floors and complex multi-region floors
        /// </summary>
        public string GetFloorsByLevel(string levelName, bool includeDetails = true)
        {
            try
            {
                // Find the level
                var level = FindLevelByName(levelName);
                if (level == null)
                {
                    return $"Error: Level '{levelName}' not found. Available levels: {GetAvailableLevelNames()}";
                }

                // Get all floors on this level
                var floors = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Floor))
                    .WherePasses(new ElementLevelFilter(level.Id))
                    .Cast<Floor>()
                    .ToList();

                if (floors.Count == 0)
                {
                    return $"No floors found on level '{levelName}'.";
                }

                var result = new StringBuilder();
                result.AppendLine($"=== FLOORS ON LEVEL '{levelName}' ===");
                result.AppendLine();

                double totalArea = 0;
                int singleFloorCount = 0;
                int complexFloorCount = 0;

                // Group floors by type
                var floorsByType = floors.GroupBy(f => GetFloorTypeName(f)).ToList();

                foreach (var typeGroup in floorsByType)
                {
                    result.AppendLine($"▶ Floor Type: {typeGroup.Key}");
                    result.AppendLine($"  Count: {typeGroup.Count()}");

                    double typeArea = 0;

                    foreach (var floor in typeGroup)
                    {
                        // Get floor area
                        double area = GetFloorArea(floor);
                        typeArea += area;
                        totalArea += area;

                        // Determine if this is a single floor or complex (multi-region) floor
                        int boundaryLoopCount = GetFloorBoundaryLoopCount(floor);
                        bool isComplexFloor = boundaryLoopCount > 1;

                        if (isComplexFloor)
                            complexFloorCount++;
                        else
                            singleFloorCount++;

                        if (includeDetails)
                        {
                            result.AppendLine();
                            result.AppendLine($"  • Floor ID: {floor.Id.Value}");
                            result.AppendLine($"    Area: {area:F2} m² ({area * 10.764:F2} ft²)");
                            result.AppendLine($"    Complexity: {(isComplexFloor ? $"COMPLEX ({boundaryLoopCount} regions/openings)" : "SINGLE (simple boundary)")}");

                            // Get additional parameters
                            var thickness = floor.LookupParameter("Thickness");
                            if (thickness != null && thickness.HasValue)
                            {
                                result.AppendLine($"    Thickness: {thickness.AsDouble() * 304.8:F0} mm");
                            }

                            var volume = floor.LookupParameter("Volume");
                            if (volume != null && volume.HasValue)
                            {
                                result.AppendLine($"    Volume: {volume.AsDouble() * 0.0283168:F2} m³");
                            }

                            // Get structural info
                            var structural = floor.LookupParameter("Structural");
                            if (structural != null && structural.HasValue)
                            {
                                result.AppendLine($"    Structural: {(structural.AsInteger() == 1 ? "Yes" : "No")}");
                            }
                        }
                    }

                    result.AppendLine($"  Subtotal Area: {typeArea:F2} m²");
                    result.AppendLine();
                }

                result.AppendLine("=== SUMMARY ===");
                result.AppendLine($"Total Floors: {floors.Count}");
                result.AppendLine($"  - Simple Floors (single boundary): {singleFloorCount}");
                result.AppendLine($"  - Complex Floors (multi-region/openings): {complexFloorCount}");
                result.AppendLine($"Total Floor Area: {totalArea:F2} m² ({totalArea * 10.764:F2} ft²)");

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error getting floors by level: {ex.Message}";
            }
        }

        /// <summary>
        /// Gets the type name of a floor
        /// </summary>
        public string GetFloorTypeName(Floor floor)
        {
            try
            {
                var floorType = _doc.GetElement(floor.GetTypeId()) as FloorType;
                return floorType?.Name ?? "Unknown Type";
            }
            catch
            {
                return "Unknown Type";
            }
        }

        /// <summary>
        /// Gets the area of a floor in square meters
        /// </summary>
        public double GetFloorArea(Floor floor)
        {
            try
            {
                // Try to get area parameter
                var areaParam = floor.LookupParameter("Area");
                if (areaParam != null && areaParam.HasValue)
                {
                    // Convert from sq ft to sq meters
                    return areaParam.AsDouble() * 0.092903;
                }

                // Fallback: calculate from geometry
                var geomOptions = new Options();
                var geomElem = floor.get_Geometry(geomOptions);
                if (geomElem != null)
                {
                    double totalArea = 0;
                    foreach (var geomObj in geomElem)
                    {
                        if (geomObj is Solid solid && solid.Volume > 0)
                        {
                            foreach (Face face in solid.Faces)
                            {
                                if (face is PlanarFace pf)
                                {
                                    // Get top face (normal pointing up)
                                    if (Math.Abs(pf.FaceNormal.Z - 1) < 0.01)
                                    {
                                        totalArea += pf.Area * 0.092903; // Convert to m²
                                    }
                                }
                            }
                        }
                    }
                    if (totalArea > 0) return totalArea;
                }

                return 0;
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// Gets the number of boundary loops in a floor (for complexity determination)
        /// </summary>
        public int GetFloorBoundaryLoopCount(Floor floor)
        {
            try
            {
                // Get the floor sketch to determine boundary complexity
                var sketch = _doc.GetElement(floor.SketchId) as Sketch;
                if (sketch != null)
                {
                    var profile = sketch.Profile;
                    return profile.Size;
                }

                // Alternative: use geometry to count faces
                var geomOptions = new Options();
                var geomElem = floor.get_Geometry(geomOptions);
                if (geomElem != null)
                {
                    foreach (var geomObj in geomElem)
                    {
                        if (geomObj is Solid solid && solid.Volume > 0)
                        {
                            foreach (Face face in solid.Faces)
                            {
                                if (face is PlanarFace pf && Math.Abs(pf.FaceNormal.Z - 1) < 0.01)
                                {
                                    // Count edge loops on this face
                                    return face.EdgeLoops.Size;
                                }
                            }
                        }
                    }
                }

                return 1; // Default to single
            }
            catch
            {
                return 1;
            }
        }

        /// <summary>
        /// Finds elevation changes between floors on the same level (שינויי מפלסים באותו מפלס).
        /// Detects when two or more floors are assigned to the same Revit level but have different actual elevations.
        /// </summary>
        public string FindFloorElevationChanges(string levelName = null, double toleranceCm = 1, bool includeDetails = true, int maxResults = 50)
        {
            try
            {
                var result = new StringBuilder();
                double toleranceFt = toleranceCm / 30.48; // Convert cm to feet

                result.AppendLine("=== FLOOR ELEVATION CHANGES ANALYSIS (שינויי מפלסים באותו מפלס) ===");
                result.AppendLine();
                result.AppendLine("Definition: Floors assigned to the SAME level but with DIFFERENT actual elevations.");
                result.AppendLine($"Tolerance: {toleranceCm} cm (differences smaller than this are ignored)");
                result.AppendLine();

                // Get all levels
                var levels = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Level))
                    .Cast<Level>()
                    .OrderBy(l => l.Elevation)
                    .ToList();

                if (!string.IsNullOrEmpty(levelName))
                {
                    var specificLevel = levels.FirstOrDefault(l => l.Name.Equals(levelName, StringComparison.OrdinalIgnoreCase));
                    if (specificLevel == null)
                    {
                        return $"Error: Level '{levelName}' not found. Available levels: {GetAvailableLevelNames()}";
                    }
                    levels = new List<Level> { specificLevel };
                    result.AppendLine($"Checking level: {levelName}");
                    result.AppendLine();
                }

                // Get all floors grouped by their assigned level
                var allFloors = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Floor))
                    .WhereElementIsNotElementType()
                    .Cast<Floor>()
                    .ToList();

                if (allFloors.Count == 0)
                {
                    return "No floors found in the project.";
                }

                // Group floors by their level assignment
                var floorsGroupedByLevel = new Dictionary<string, List<(Floor floor, double topElevation)>>();

                foreach (var floor in allFloors)
                {
                    string floorLevelName = GetFloorLevelName(floor);
                    double topElevation = GetFloorTopElevation(floor);

                    if (!floorsGroupedByLevel.ContainsKey(floorLevelName))
                    {
                        floorsGroupedByLevel[floorLevelName] = new List<(Floor, double)>();
                    }
                    floorsGroupedByLevel[floorLevelName].Add((floor, topElevation));
                }

                // Filter to only levels we're checking
                if (!string.IsNullOrEmpty(levelName))
                {
                    floorsGroupedByLevel = floorsGroupedByLevel
                        .Where(kvp => kvp.Key.Equals(levelName, StringComparison.OrdinalIgnoreCase))
                        .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
                }

                // Find levels with elevation changes
                var levelsWithChanges = new List<(string levelName, List<(Floor floor, double elevation)> floors, double minElev, double maxElev, double difference)>();
                int totalFloorsChecked = 0;
                int levelsWithMultipleFloors = 0;

                foreach (var kvp in floorsGroupedByLevel)
                {
                    var floorsOnLevel = kvp.Value;
                    totalFloorsChecked += floorsOnLevel.Count;

                    if (floorsOnLevel.Count < 2)
                        continue; // Need at least 2 floors to compare

                    levelsWithMultipleFloors++;

                    double minElevation = floorsOnLevel.Min(f => f.topElevation);
                    double maxElevation = floorsOnLevel.Max(f => f.topElevation);
                    double elevationDiff = maxElevation - minElevation;

                    // Check if difference exceeds tolerance
                    if (elevationDiff > toleranceFt)
                    {
                        levelsWithChanges.Add((kvp.Key, floorsOnLevel, minElevation, maxElevation, elevationDiff));
                    }
                }

                // Summary
                result.AppendLine("=== SUMMARY ===");
                result.AppendLine($"Total floors analyzed: {totalFloorsChecked}");
                result.AppendLine($"Levels with 2+ floors: {levelsWithMultipleFloors}");
                result.AppendLine($"Levels with elevation changes: {levelsWithChanges.Count}");
                result.AppendLine();

                if (levelsWithChanges.Count == 0)
                {
                    result.AppendLine("✓ No elevation changes detected!");
                    result.AppendLine();
                    result.AppendLine("All floors on the same level have consistent elevations (within tolerance).");
                    return result.ToString();
                }

                result.AppendLine($"⚠ Found {levelsWithChanges.Count} LEVEL(S) WITH ELEVATION CHANGES:");
                result.AppendLine();

                int displayCount = 0;
                foreach (var levelData in levelsWithChanges.OrderByDescending(l => l.difference).Take(maxResults))
                {
                    displayCount++;
                    double diffCm = levelData.difference * 30.48;
                    double diffMm = levelData.difference * 304.8;

                    result.AppendLine($"[{displayCount}] Level: {levelData.levelName}");
                    result.AppendLine($"    Floors on this level: {levelData.floors.Count}");
                    result.AppendLine($"    Elevation range: {levelData.minElev * 0.3048:F3}m to {levelData.maxElev * 0.3048:F3}m");
                    result.AppendLine($"    ⚠ ELEVATION DIFFERENCE: {diffCm:F1} cm ({diffMm:F0} mm)");

                    if (includeDetails)
                    {
                        result.AppendLine();
                        result.AppendLine("    Floor Details:");

                        // Group floors by their elevation
                        var floorsByElevation = levelData.floors
                            .GroupBy(f => Math.Round(f.elevation * 304.8)) // Group by mm to avoid floating point issues
                            .OrderBy(g => g.Key)
                            .ToList();

                        foreach (var elevGroup in floorsByElevation)
                        {
                            double elevM = elevGroup.First().elevation * 0.3048;
                            result.AppendLine($"      At elevation {elevM:F3}m ({elevGroup.Count()} floor(s)):");

                            foreach (var (floor, elev) in elevGroup)
                            {
                                result.AppendLine($"        • Floor ID: {floor.Id.Value}");
                                result.AppendLine($"          Type: {GetFloorTypeName(floor)}");
                                result.AppendLine($"          Area: {GetFloorArea(floor):F2} m²");
                            }
                        }
                    }

                    result.AppendLine();
                }

                if (levelsWithChanges.Count > maxResults)
                {
                    result.AppendLine($"... and {levelsWithChanges.Count - maxResults} more levels with elevation changes");
                    result.AppendLine();
                }

                result.AppendLine("=== RECOMMENDATION ===");
                result.AppendLine("Elevation changes on the same level may indicate:");
                result.AppendLine("- Intentional split-level design (document if valid)");
                result.AppendLine("- Modeling error (floors assigned to wrong level)");
                result.AppendLine("- Stepped floor transitions or sunken areas");
                result.AppendLine("Consider reviewing and verifying these floors.");

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error finding floor elevation changes: {ex.Message}";
            }
        }

        /// <summary>
        /// Gets the top surface elevation of a floor in feet
        /// </summary>
        private double GetFloorTopElevation(Floor floor)
        {
            try
            {
                var bbox = floor.get_BoundingBox(null);
                if (bbox != null)
                {
                    return bbox.Max.Z;
                }

                // Fallback to geometry
                var geomOptions = new Options();
                var geomElem = floor.get_Geometry(geomOptions);
                if (geomElem != null)
                {
                    foreach (var geomObj in geomElem)
                    {
                        if (geomObj is Solid solid && solid.Volume > 0)
                        {
                            foreach (Face face in solid.Faces)
                            {
                                if (face is PlanarFace pf && Math.Abs(pf.FaceNormal.Z - 1) < 0.01)
                                {
                                    // Top face - get any point's Z
                                    var edgeLoop = face.EdgeLoops.get_Item(0);
                                    var edge = edgeLoop.get_Item(0) as Edge;
                                    if (edge != null)
                                    {
                                        return edge.AsCurve().GetEndPoint(0).Z;
                                    }
                                }
                            }
                        }
                    }
                }

                return 0;
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// Gets the level name assigned to a floor
        /// </summary>
        private string GetFloorLevelName(Floor floor)
        {
            try
            {
                var levelParam = floor.get_Parameter(BuiltInParameter.LEVEL_PARAM);
                if (levelParam != null && levelParam.HasValue)
                {
                    var level = _doc.GetElement(levelParam.AsElementId()) as Level;
                    if (level != null) return level.Name;
                }

                // Try schedule level parameter
                var scheduleLevelParam = floor.get_Parameter(BuiltInParameter.SCHEDULE_LEVEL_PARAM);
                if (scheduleLevelParam != null && scheduleLevelParam.HasValue)
                {
                    var level = _doc.GetElement(scheduleLevelParam.AsElementId()) as Level;
                    if (level != null) return level.Name;
                }

                return "Unknown Level";
            }
            catch
            {
                return "Unknown Level";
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
