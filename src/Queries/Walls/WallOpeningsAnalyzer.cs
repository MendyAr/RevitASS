using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;

namespace Structor.Queries.Walls
{
    /// <summary>
    /// Data class for geometry-detected openings (Edit Profile, void cuts, etc.)
    /// </summary>
    internal class OpeningInfo
    {
        public double Width { get; set; }
        public double Height { get; set; }
        public double CenterZ { get; set; }
        public string Type { get; set; }
    }

    /// <summary>
    /// Provides methods for analyzing wall openings (doors, windows, generic openings)
    /// </summary>
    public class WallOpeningsAnalyzer
    {
        private readonly Document _doc;

        public WallOpeningsAnalyzer(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Get all openings (doors and windows) in a specific wall
        /// </summary>
        public string GetWallOpenings(string wallId, bool includeDetails = true)
        {
            try
            {
                var result = new StringBuilder();

                // Find the wall
                if (!int.TryParse(wallId, out int wallIdInt))
                {
                    return $"Error: Invalid wall ID '{wallId}'. Must be a numeric ID.";
                }

                var wall = _doc.GetElement(new ElementId(wallIdInt)) as Wall;
                if (wall == null)
                {
                    return $"Error: Wall with ID {wallId} not found.";
                }

                result.AppendLine($"OPENINGS IN WALL ID {wallId}:");
                result.AppendLine($"Wall Type: {GetElementTypeName(wall)}");

                var wallLevelId = wall.LevelId;
                var wallLevel = wallLevelId != null && wallLevelId != ElementId.InvalidElementId
                    ? _doc.GetElement(wallLevelId) as Level
                    : null;
                result.AppendLine($"Level: {wallLevel?.Name ?? "Unknown"}");
                result.AppendLine();

                // Get wall curve and length for position calculations
                var wallLocation = wall.Location as LocationCurve;
                double wallLength = 0;
                if (wallLocation != null)
                {
                    wallLength = wallLocation.Curve.Length * 304.8; // Convert to mm
                    result.AppendLine($"Wall Length: {wallLength:F0} mm");
                }
                result.AppendLine();

                // Collect all doors, windows, and generic openings
                // Use HOST_ID_PARAM filter - more reliable than Host property for compound walls
                var doors = GetHostedElements(wall, BuiltInCategory.OST_Doors);
                var windows = GetHostedElements(wall, BuiltInCategory.OST_Windows);

                // Generic openings (wall openings without doors/windows)
                // Includes: Opening elements, rectangular wall openings, shaft openings, etc.
                var genericOpenings = new List<Element>();

                // Method 1: FindInserts
                try
                {
                    var wallOpenings = wall.FindInserts(true, true, true, true);
                    foreach (ElementId openingId in wallOpenings)
                    {
                        var element = _doc.GetElement(openingId);
                        if (element == null) continue;

                        // Skip doors and windows (already counted above)
                        var cat = element.Category;
                        if (cat != null)
                        {
                            var catId = cat.Id.Value;
                            if (catId == (int)BuiltInCategory.OST_Doors ||
                                catId == (int)BuiltInCategory.OST_Windows)
                            {
                                continue;
                            }
                        }

                        // Count ANY insert that's not a door/window as generic opening
                        genericOpenings.Add(element);
                    }
                }
                catch { }

                // Method 2: If FindInserts returned nothing, search for Opening elements by host
                if (genericOpenings.Count == 0)
                {
                    try
                    {
                        var openingElements = new FilteredElementCollector(_doc)
                            .OfClass(typeof(Opening))
                            .Cast<Opening>()
                            .Where(o => o.Host?.Id == wall.Id)
                            .ToList();
                        genericOpenings.AddRange(openingElements);
                    }
                    catch { }
                }

                int totalOpenings = doors.Count + windows.Count + genericOpenings.Count;

                // Method 3: Geometry-based detection for Edit Profile and void cuts
                // This is the most reliable method - detects ANY wall opening
                List<OpeningInfo> geometricOpenings = null;
                if (totalOpenings == 0)
                {
                    geometricOpenings = DetectGeometricOpenings(wall);
                    totalOpenings = geometricOpenings.Count;
                }

                if (totalOpenings == 0)
                {
                    result.AppendLine("No openings found in this wall.");
                    return result.ToString();
                }

                // Build summary based on what was found
                var summaryParts = new List<string>();
                if (doors.Count > 0) summaryParts.Add($"{doors.Count} door(s)");
                if (windows.Count > 0) summaryParts.Add($"{windows.Count} window(s)");
                if (genericOpenings.Count > 0) summaryParts.Add($"{genericOpenings.Count} generic opening(s)");
                if (geometricOpenings != null && geometricOpenings.Count > 0) summaryParts.Add($"{geometricOpenings.Count} geometric opening(s)");

                result.AppendLine($"SUMMARY: {totalOpenings} opening(s) - {string.Join(", ", summaryParts)}");
                result.AppendLine();

                // List doors
                if (doors.Count > 0)
                {
                    result.AppendLine($"▶ DOORS ({doors.Count}):");
                    result.AppendLine();

                    foreach (var door in doors)
                    {
                        result.AppendLine($"  • Door ID: {door.Id.Value}");

                        if (includeDetails)
                        {
                            result.AppendLine($"    Type: {GetElementTypeName(door)}");

                            // Get door dimensions
                            var widthParam = door.get_Parameter(BuiltInParameter.DOOR_WIDTH);
                            var heightParam = door.get_Parameter(BuiltInParameter.DOOR_HEIGHT);

                            if (widthParam != null && heightParam != null)
                            {
                                double width = widthParam.AsDouble() * 304.8; // to mm
                                double height = heightParam.AsDouble() * 304.8; // to mm
                                result.AppendLine($"    Dimensions: {width:F0}mm (W) x {height:F0}mm (H)");
                            }

                            // Get position along wall
                            if (wallLocation != null && door.Location is LocationPoint doorLoc)
                            {
                                var wallCurve = wallLocation.Curve;
                                var doorPoint = doorLoc.Point;
                                var projection = wallCurve.Project(doorPoint);
                                if (projection != null)
                                {
                                    double distanceFromStart = projection.Parameter * wallCurve.Length * 304.8;
                                    result.AppendLine($"    Position: {distanceFromStart:F0}mm from wall start");
                                }
                            }

                            result.AppendLine();
                        }
                    }
                }

                // List windows
                if (windows.Count > 0)
                {
                    result.AppendLine($"▶ WINDOWS ({windows.Count}):");
                    result.AppendLine();

                    foreach (var window in windows)
                    {
                        result.AppendLine($"  • Window ID: {window.Id.Value}");

                        if (includeDetails)
                        {
                            result.AppendLine($"    Type: {GetElementTypeName(window)}");

                            // Get window dimensions
                            var widthParam = window.get_Parameter(BuiltInParameter.WINDOW_WIDTH);
                            var heightParam = window.get_Parameter(BuiltInParameter.WINDOW_HEIGHT);
                            var sillParam = window.get_Parameter(BuiltInParameter.INSTANCE_SILL_HEIGHT_PARAM);

                            if (widthParam != null && heightParam != null)
                            {
                                double width = widthParam.AsDouble() * 304.8; // to mm
                                double height = heightParam.AsDouble() * 304.8; // to mm
                                result.AppendLine($"    Dimensions: {width:F0}mm (W) x {height:F0}mm (H)");

                                if (sillParam != null)
                                {
                                    double sillHeight = sillParam.AsDouble() * 304.8;
                                    result.AppendLine($"    Sill Height: {sillHeight:F0}mm");
                                }
                            }

                            // Get position along wall
                            if (wallLocation != null && window.Location is LocationPoint winLoc)
                            {
                                var wallCurve = wallLocation.Curve;
                                var winPoint = winLoc.Point;
                                var projection = wallCurve.Project(winPoint);
                                if (projection != null)
                                {
                                    double distanceFromStart = projection.Parameter * wallCurve.Length * 304.8;
                                    result.AppendLine($"    Position: {distanceFromStart:F0}mm from wall start");
                                }
                            }

                            result.AppendLine();
                        }
                    }
                }

                // List generic openings
                if (genericOpenings.Count > 0)
                {
                    result.AppendLine($"▶ GENERIC OPENINGS ({genericOpenings.Count}):");
                    result.AppendLine();

                    foreach (var element in genericOpenings)
                    {
                        result.AppendLine($"  • Opening ID: {element.Id.Value}");
                        result.AppendLine($"    Category: {element.Category?.Name ?? "Unknown"}");

                        if (includeDetails)
                        {
                            try
                            {
                                // Try to get dimensions from Opening class
                                if (element is Opening opening && opening.IsRectBoundary)
                                {
                                    var boundary = opening.BoundaryCurves;
                                    if (boundary != null && boundary.Size > 0)
                                    {
                                        double minX = double.MaxValue, maxX = double.MinValue;
                                        double minY = double.MaxValue, maxY = double.MinValue;
                                        double minZ = double.MaxValue, maxZ = double.MinValue;

                                        foreach (Curve curve in boundary)
                                        {
                                            var start = curve.GetEndPoint(0);
                                            var end = curve.GetEndPoint(1);

                                            minX = Math.Min(minX, Math.Min(start.X, end.X));
                                            maxX = Math.Max(maxX, Math.Max(start.X, end.X));
                                            minY = Math.Min(minY, Math.Min(start.Y, end.Y));
                                            maxY = Math.Max(maxY, Math.Max(start.Y, end.Y));
                                            minZ = Math.Min(minZ, Math.Min(start.Z, end.Z));
                                            maxZ = Math.Max(maxZ, Math.Max(start.Z, end.Z));
                                        }

                                        double width = Math.Max(maxX - minX, maxY - minY) * 304.8;
                                        double height = (maxZ - minZ) * 304.8;

                                        if (width > 1 && height > 1)
                                        {
                                            result.AppendLine($"    Dimensions: {width:F0}mm (W) x {height:F0}mm (H)");
                                        }
                                    }
                                }
                                else
                                {
                                    // Try to get dimensions from bounding box
                                    var bbox = element.get_BoundingBox(null);
                                    if (bbox != null)
                                    {
                                        double width = Math.Max(bbox.Max.X - bbox.Min.X, bbox.Max.Y - bbox.Min.Y) * 304.8;
                                        double height = (bbox.Max.Z - bbox.Min.Z) * 304.8;
                                        if (width > 1 && height > 1)
                                        {
                                            result.AppendLine($"    Dimensions: ~{width:F0}mm (W) x ~{height:F0}mm (H)");
                                        }
                                    }
                                }
                            }
                            catch { }

                            result.AppendLine();
                        }
                    }
                }

                // List geometric openings (detected via face geometry analysis)
                if (geometricOpenings != null && geometricOpenings.Count > 0)
                {
                    result.AppendLine($"▶ GEOMETRIC OPENINGS ({geometricOpenings.Count}):");
                    result.AppendLine("  (Detected via geometry analysis - Edit Profile, void cuts, or other modifications)");
                    result.AppendLine();

                    int openingIndex = 1;
                    foreach (var opening in geometricOpenings)
                    {
                        result.AppendLine($"  • Opening #{openingIndex}: {opening.Type}");

                        if (includeDetails)
                        {
                            result.AppendLine($"    Dimensions: {opening.Width:F0}mm (W) x {opening.Height:F0}mm (H)");
                            result.AppendLine($"    Center Height: {opening.CenterZ:F0}mm above level");
                        }

                        result.AppendLine();
                        openingIndex++;
                    }
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error getting wall openings: {ex.Message}";
            }
        }

        /// <summary>
        /// Analyze openings in all walls, or walls on a specific level
        /// </summary>
        public string AnalyzeWallOpenings(string levelName = null, string wallFunction = null, bool includeDetails = true)
        {
            try
            {
                var result = new StringBuilder();

                result.AppendLine("WALL OPENINGS ANALYSIS");
                result.AppendLine("===================");

                if (!string.IsNullOrEmpty(levelName))
                {
                    result.AppendLine($"Level: {levelName}");
                }
                if (!string.IsNullOrEmpty(wallFunction))
                {
                    result.AppendLine($"Wall Function: {wallFunction}");
                }
                result.AppendLine();

                // Get walls
                var wallsCollector = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Wall))
                    .WhereElementIsNotElementType();

                // Filter by level if specified
                if (!string.IsNullOrEmpty(levelName))
                {
                    var level = new FilteredElementCollector(_doc)
                        .OfClass(typeof(Level))
                        .Cast<Level>()
                        .FirstOrDefault(l => l.Name.Equals(levelName, StringComparison.OrdinalIgnoreCase));

                    if (level == null)
                    {
                        return $"Error: Level '{levelName}' not found.";
                    }

                    wallsCollector = wallsCollector.WherePasses(new ElementLevelFilter(level.Id));
                }

                var walls = wallsCollector.Cast<Wall>().ToList();

                // Filter by function if specified
                if (!string.IsNullOrEmpty(wallFunction))
                {
                    bool isArchitectural = wallFunction.Equals("architectural", StringComparison.OrdinalIgnoreCase) ||
                                         wallFunction.Contains("ארכיטקטוני");
                    bool isStructural = wallFunction.Equals("structural", StringComparison.OrdinalIgnoreCase) ||
                                      wallFunction.Contains("קונסטרוקט");

                    if (isArchitectural || isStructural)
                    {
                        walls = walls.Where(w => IsStructuralWall(w) == isStructural).ToList();
                    }
                }

                if (walls.Count == 0)
                {
                    result.AppendLine("No walls found matching the criteria.");
                    return result.ToString();
                }

                // Analyze each wall by checking inserts directly
                var wallsWithOpenings = new List<(Wall wall, int doorCount, int windowCount, int genericCount, double length)>();
                var wallsWithoutOpenings = new List<(Wall wall, double length)>();

                foreach (var wall in walls)
                {
                    // Use HOST_ID_PARAM filter - more reliable than FindInserts for compound walls
                    var doors = GetHostedElements(wall, BuiltInCategory.OST_Doors);
                    var windows = GetHostedElements(wall, BuiltInCategory.OST_Windows);

                    int doorsInWall = doors.Count;
                    int windowsInWall = windows.Count;
                    int genericOpenings = 0;

                    // Method 1: FindInserts for generic Opening elements and wall cuts
                    try
                    {
                        var inserts = wall.FindInserts(true, true, true, true);

                        foreach (ElementId insertId in inserts)
                        {
                            var insert = _doc.GetElement(insertId);
                            if (insert == null) continue;

                            // Check if it's already counted as door or window
                            var cat = insert.Category;
                            if (cat != null)
                            {
                                var catId = cat.Id.Value;
                                if (catId == (int)BuiltInCategory.OST_Doors ||
                                    catId == (int)BuiltInCategory.OST_Windows)
                                {
                                    continue; // Already counted via GetHostedElements
                                }
                            }

                            // Count ANY insert that's not a door/window as generic opening
                            genericOpenings++;
                        }
                    }
                    catch { }

                    // Method 2: If FindInserts returned nothing, check for Opening elements by host
                    if (genericOpenings == 0 && doorsInWall == 0 && windowsInWall == 0)
                    {
                        try
                        {
                            // Search for Opening elements that reference this wall
                            var openingElements = new FilteredElementCollector(_doc)
                                .OfClass(typeof(Opening))
                                .Cast<Opening>()
                                .Where(o => o.Host?.Id == wall.Id)
                                .ToList();
                            genericOpenings = openingElements.Count;
                        }
                        catch { }
                    }

                    // Method 3: Geometry-based detection for Edit Profile and void cuts
                    // This detects ANY opening regardless of how it was created
                    if (genericOpenings == 0 && doorsInWall == 0 && windowsInWall == 0)
                    {
                        var geometricOpenings = DetectGeometricOpenings(wall);
                        genericOpenings = geometricOpenings.Count;
                    }

                    var wallLocation = wall.Location as LocationCurve;
                    double wallLength = 0;
                    if (wallLocation != null)
                    {
                        wallLength = wallLocation.Curve.Length * 304.8; // to mm
                    }

                    int totalOpeningsInWall = doorsInWall + windowsInWall + genericOpenings;

                    if (totalOpeningsInWall > 0)
                    {
                        wallsWithOpenings.Add((wall, doorsInWall, windowsInWall, genericOpenings, wallLength));
                    }
                    else
                    {
                        wallsWithoutOpenings.Add((wall, wallLength));
                    }
                }

                // Calculate totals
                int totalDoors = wallsWithOpenings.Sum(w => w.doorCount);
                int totalWindows = wallsWithOpenings.Sum(w => w.windowCount);
                int totalGeneric = wallsWithOpenings.Sum(w => w.genericCount);

                // Summary
                result.AppendLine($"SUMMARY:");
                result.AppendLine($"  Total Walls Analyzed: {walls.Count}");
                result.AppendLine($"  Walls with Openings: {wallsWithOpenings.Count}");
                result.AppendLine($"  Walls without Openings: {wallsWithoutOpenings.Count}");
                result.AppendLine($"  Total Doors: {totalDoors}");
                result.AppendLine($"  Total Windows: {totalWindows}");
                result.AppendLine($"  Total Generic Openings: {totalGeneric}");
                result.AppendLine();

                // Walls with openings
                if (wallsWithOpenings.Count > 0)
                {
                    result.AppendLine($"▶ WALLS WITH OPENINGS ({wallsWithOpenings.Count}):");
                    result.AppendLine();

                    var sortedWalls = wallsWithOpenings
                        .OrderByDescending(w => w.doorCount + w.windowCount + w.genericCount)
                        .ToList();

                    foreach (var (wall, doorCount, windowCount, genericCount, length) in sortedWalls)
                    {
                        int totalOpenings = doorCount + windowCount + genericCount;
                        result.AppendLine($"  • Wall ID: {wall.Id.Value}");

                        if (includeDetails)
                        {
                            result.AppendLine($"    Type: {GetElementTypeName(wall)}");

                            var levelId = wall.LevelId;
                            var level = levelId != null && levelId != ElementId.InvalidElementId
                                ? _doc.GetElement(levelId) as Level
                                : null;
                            result.AppendLine($"    Level: {level?.Name ?? "Unknown"}");
                            result.AppendLine($"    Length: {length:F0}mm");

                            var openingDetails = new List<string>();
                            if (doorCount > 0) openingDetails.Add($"{doorCount} door(s)");
                            if (windowCount > 0) openingDetails.Add($"{windowCount} window(s)");
                            if (genericCount > 0) openingDetails.Add($"{genericCount} generic opening(s)");

                            result.AppendLine($"    Openings: {totalOpenings} ({string.Join(", ", openingDetails)})");

                            if (length > 0)
                            {
                                double openingDensity = totalOpenings / (length / 1000.0);
                                result.AppendLine($"    Density: {openingDensity:F2} openings/meter");
                            }
                        }
                        else
                        {
                            result.AppendLine($"    {totalOpenings} opening(s): {doorCount} door(s), {windowCount} window(s)");
                        }

                        result.AppendLine();
                    }
                }

                // Walls without openings
                if (wallsWithoutOpenings.Count > 0)
                {
                    result.AppendLine($"▶ WALLS WITHOUT OPENINGS ({wallsWithoutOpenings.Count}):");
                    result.AppendLine();

                    double totalLengthNoOpenings = wallsWithoutOpenings.Sum(w => w.length);
                    result.AppendLine($"  Total Length: {totalLengthNoOpenings:F0}mm ({totalLengthNoOpenings / 1000:F1}m)");
                    result.AppendLine();

                    if (includeDetails)
                    {
                        foreach (var (wall, length) in wallsWithoutOpenings.Take(10))
                        {
                            result.AppendLine($"  • Wall ID: {wall.Id.Value}");
                            result.AppendLine($"    Type: {GetElementTypeName(wall)}");

                            var levelId = wall.LevelId;
                            var level = levelId != null && levelId != ElementId.InvalidElementId
                                ? _doc.GetElement(levelId) as Level
                                : null;
                            result.AppendLine($"    Level: {level?.Name ?? "Unknown"}");
                            result.AppendLine($"    Length: {length:F0}mm");
                            result.AppendLine();
                        }

                        if (wallsWithoutOpenings.Count > 10)
                        {
                            result.AppendLine($"  ... and {wallsWithoutOpenings.Count - 10} more walls");
                            result.AppendLine();
                        }
                    }
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error analyzing wall openings: {ex.Message}";
            }
        }

        /// <summary>
        /// Get all openings (doors or windows) by type, optionally filtered by level
        /// </summary>
        public string GetOpeningsByType(string openingType, string levelName = null, bool includeDetails = true, int limit = 50)
        {
            try
            {
                var result = new StringBuilder();

                bool isDoor = openingType.Equals("door", StringComparison.OrdinalIgnoreCase) ||
                            openingType.Equals("doors", StringComparison.OrdinalIgnoreCase) ||
                            openingType.Contains("דלת");

                bool isWindow = openingType.Equals("window", StringComparison.OrdinalIgnoreCase) ||
                              openingType.Equals("windows", StringComparison.OrdinalIgnoreCase) ||
                              openingType.Contains("חלון");

                if (!isDoor && !isWindow)
                {
                    return $"Error: Invalid opening type '{openingType}'. Must be 'door' or 'window'.";
                }

                string typeLabel = isDoor ? "DOORS" : "WINDOWS";
                BuiltInCategory category = isDoor ? BuiltInCategory.OST_Doors : BuiltInCategory.OST_Windows;

                result.AppendLine($"{typeLabel} IN PROJECT");
                result.AppendLine("===================");

                if (!string.IsNullOrEmpty(levelName))
                {
                    result.AppendLine($"Level: {levelName}");
                }
                result.AppendLine();

                // Get openings
                var openingsCollector = new FilteredElementCollector(_doc)
                    .OfCategory(category)
                    .WhereElementIsNotElementType();

                // Filter by level if specified
                if (!string.IsNullOrEmpty(levelName))
                {
                    var level = new FilteredElementCollector(_doc)
                        .OfClass(typeof(Level))
                        .Cast<Level>()
                        .FirstOrDefault(l => l.Name.Equals(levelName, StringComparison.OrdinalIgnoreCase));

                    if (level == null)
                    {
                        return $"Error: Level '{levelName}' not found.";
                    }

                    openingsCollector = openingsCollector.WherePasses(new ElementLevelFilter(level.Id));
                }

                var openings = openingsCollector.Cast<FamilyInstance>().ToList();

                if (openings.Count == 0)
                {
                    result.AppendLine($"No {typeLabel.ToLower()} found.");
                    return result.ToString();
                }

                // Group by type
                var groupedByType = openings.GroupBy(o => GetElementTypeName(o));

                result.AppendLine($"SUMMARY:");
                result.AppendLine($"  Total {typeLabel}: {openings.Count}");
                result.AppendLine($"  Types: {groupedByType.Count()}");
                result.AppendLine();

                // Group by host wall - check both Host property and HOST_ID_PARAM for reliability
                var withHost = openings.Where(o =>
                    o.Host != null ||
                    (o.get_Parameter(BuiltInParameter.HOST_ID_PARAM)?.AsElementId() ?? ElementId.InvalidElementId) != ElementId.InvalidElementId
                ).ToList();
                var withoutHost = openings.Where(o =>
                    o.Host == null &&
                    (o.get_Parameter(BuiltInParameter.HOST_ID_PARAM)?.AsElementId() ?? ElementId.InvalidElementId) == ElementId.InvalidElementId
                ).ToList();

                result.AppendLine($"  Hosted in Walls: {withHost.Count}");
                result.AppendLine($"  Not Hosted: {withoutHost.Count}");
                result.AppendLine();

                // Show by type
                result.AppendLine($"▶ BY TYPE:");
                result.AppendLine();

                foreach (var typeGroup in groupedByType.OrderByDescending(g => g.Count()))
                {
                    result.AppendLine($"  • {typeGroup.Key}: {typeGroup.Count()} instance(s)");

                    if (includeDetails)
                    {
                        foreach (var opening in typeGroup.Take(5))
                        {
                            result.AppendLine($"    - ID: {opening.Id.Value}");

                            // Try Host property first, then HOST_ID_PARAM as fallback
                            var host = opening.Host as Wall;
                            if (host == null)
                            {
                                var hostIdParam = opening.get_Parameter(BuiltInParameter.HOST_ID_PARAM);
                                if (hostIdParam != null)
                                {
                                    var hostId = hostIdParam.AsElementId();
                                    if (hostId != ElementId.InvalidElementId)
                                    {
                                        host = _doc.GetElement(hostId) as Wall;
                                    }
                                }
                            }

                            if (host != null)
                            {
                                result.AppendLine($"      Host Wall: {host.Id.Value} ({GetElementTypeName(host)})");
                            }
                            else
                            {
                                result.AppendLine($"      Host Wall: None (orphaned)");
                            }

                            var openingLevelId = opening.LevelId;
                            var openingLevel = openingLevelId != null && openingLevelId != ElementId.InvalidElementId
                                ? _doc.GetElement(openingLevelId) as Level
                                : null;
                            result.AppendLine($"      Level: {openingLevel?.Name ?? "Unknown"}");
                        }

                        if (typeGroup.Count() > 5)
                        {
                            result.AppendLine($"    ... and {typeGroup.Count() - 5} more");
                        }

                        result.AppendLine();
                    }
                }

                // Show orphaned openings if any
                if (withoutHost.Count > 0)
                {
                    result.AppendLine($"ORPHANED {typeLabel} (NOT HOSTED IN WALLS):");
                    result.AppendLine();

                    foreach (var orphan in withoutHost.Take(10))
                    {
                        result.AppendLine($"  • ID: {orphan.Id.Value}");
                        result.AppendLine($"    Type: {GetElementTypeName(orphan)}");

                        var orphanLevelId = orphan.LevelId;
                        var orphanLevel = orphanLevelId != null && orphanLevelId != ElementId.InvalidElementId
                            ? _doc.GetElement(orphanLevelId) as Level
                            : null;
                        result.AppendLine($"    Level: {orphanLevel?.Name ?? "Unknown"}");
                        result.AppendLine();
                    }

                    if (withoutHost.Count > 10)
                    {
                        result.AppendLine($"  ... and {withoutHost.Count - 10} more orphaned {typeLabel.ToLower()}");
                        result.AppendLine();
                    }
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error getting openings by type: {ex.Message}";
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

        /// <summary>
        /// Gets all FamilyInstances of a specific category that are hosted in a specific wall.
        /// Uses HOST_ID_PARAM filter which is more reliable than FindInserts for compound walls.
        /// </summary>
        private List<FamilyInstance> GetHostedElements(Wall wall, BuiltInCategory category)
        {
            try
            {
                // Create a parameter filter for HOST_ID_PARAM
                var hostIdParamId = new ElementId(BuiltInParameter.HOST_ID_PARAM);
                var pvp = new ParameterValueProvider(hostIdParamId);
                var rule = new FilterElementIdRule(pvp, new FilterNumericEquals(), wall.Id);
                var filter = new ElementParameterFilter(rule);

                return new FilteredElementCollector(_doc)
                    .OfCategory(category)
                    .WhereElementIsNotElementType()
                    .WherePasses(filter)
                    .Cast<FamilyInstance>()
                    .ToList();
            }
            catch
            {
                // Fallback: use the Host property approach
                return new FilteredElementCollector(_doc)
                    .OfCategory(category)
                    .WhereElementIsNotElementType()
                    .Cast<FamilyInstance>()
                    .Where(fi => fi.Host?.Id == wall.Id)
                    .ToList();
            }
        }

        /// <summary>
        /// Detects openings in a wall by analyzing face geometry.
        /// Finds holes/voids regardless of how they were created (Edit Profile, void families, etc.)
        /// This is the most reliable method for detecting ANY wall opening.
        /// </summary>
        private List<OpeningInfo> DetectGeometricOpenings(Wall wall)
        {
            var openings = new List<OpeningInfo>();

            try
            {
                // Get wall exterior face using HostObjectUtils (fastest and most reliable)
                var exteriorFaceRefs = HostObjectUtils.GetSideFaces(wall, ShellLayerType.Exterior);

                if (exteriorFaceRefs != null && exteriorFaceRefs.Count > 0)
                {
                    foreach (var faceRef in exteriorFaceRefs)
                    {
                        var face = wall.GetGeometryObjectFromReference(faceRef) as Face;

                        if (face != null)
                        {
                            // EdgeLoops: First loop = outer boundary, Additional loops = holes/openings
                            var edgeLoops = face.EdgeLoops;

                            if (edgeLoops.Size > 1)
                            {
                                // Skip first loop (outer boundary), process holes
                                for (int i = 1; i < edgeLoops.Size; i++)
                                {
                                    var hole = edgeLoops.get_Item(i);
                                    var openingInfo = AnalyzeHoleBoundary(hole);
                                    if (openingInfo != null)
                                    {
                                        openings.Add(openingInfo);
                                    }
                                }
                            }
                        }
                    }
                }

                // Also check interior faces if exterior didn't find anything
                if (openings.Count == 0)
                {
                    var interiorFaceRefs = HostObjectUtils.GetSideFaces(wall, ShellLayerType.Interior);

                    if (interiorFaceRefs != null && interiorFaceRefs.Count > 0)
                    {
                        foreach (var faceRef in interiorFaceRefs)
                        {
                            var face = wall.GetGeometryObjectFromReference(faceRef) as Face;

                            if (face != null)
                            {
                                var edgeLoops = face.EdgeLoops;

                                if (edgeLoops.Size > 1)
                                {
                                    for (int i = 1; i < edgeLoops.Size; i++)
                                    {
                                        var hole = edgeLoops.get_Item(i);
                                        var openingInfo = AnalyzeHoleBoundary(hole);
                                        if (openingInfo != null)
                                        {
                                            openings.Add(openingInfo);
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
                // Geometry analysis failed - return empty list
            }

            return openings;
        }

        /// <summary>
        /// Analyzes an edge loop (hole boundary) and extracts opening dimensions
        /// </summary>
        private OpeningInfo AnalyzeHoleBoundary(EdgeArray edgeLoop)
        {
            try
            {
                double minX = double.MaxValue, maxX = double.MinValue;
                double minY = double.MaxValue, maxY = double.MinValue;
                double minZ = double.MaxValue, maxZ = double.MinValue;

                foreach (Edge edge in edgeLoop)
                {
                    var curve = edge.AsCurve();
                    var start = curve.GetEndPoint(0);
                    var end = curve.GetEndPoint(1);

                    minX = Math.Min(minX, Math.Min(start.X, end.X));
                    maxX = Math.Max(maxX, Math.Max(start.X, end.X));
                    minY = Math.Min(minY, Math.Min(start.Y, end.Y));
                    maxY = Math.Max(maxY, Math.Max(start.Y, end.Y));
                    minZ = Math.Min(minZ, Math.Min(start.Z, end.Z));
                    maxZ = Math.Max(maxZ, Math.Max(start.Z, end.Z));
                }

                // Calculate dimensions in mm (convert from feet)
                double width = Math.Max(maxX - minX, maxY - minY) * 304.8;
                double height = (maxZ - minZ) * 304.8;

                // Filter out tiny gaps (less than 50mm)
                if (width < 50 || height < 50) return null;

                return new OpeningInfo
                {
                    Width = width,
                    Height = height,
                    CenterZ = (minZ + maxZ) / 2 * 304.8,
                    Type = ClassifyOpeningByDimensions(width, height)
                };
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Classifies opening type based on typical dimensions
        /// </summary>
        private string ClassifyOpeningByDimensions(double widthMm, double heightMm)
        {
            // Heuristic classification based on typical architectural dimensions
            // Door: typically 700-1200mm wide, 2000-2400mm high
            if (heightMm > 1800 && widthMm >= 600 && widthMm <= 1500)
                return "Door (estimated)";

            // Window: typically various widths, 400-1800mm high, not floor-to-ceiling
            if (heightMm >= 400 && heightMm <= 1800 && widthMm >= 300)
                return "Window (estimated)";

            // Large opening: could be storefront, garage door, etc.
            if (widthMm > 2000 || heightMm > 2400)
                return "Large Opening";

            return "Generic Opening";
        }
    }
}
