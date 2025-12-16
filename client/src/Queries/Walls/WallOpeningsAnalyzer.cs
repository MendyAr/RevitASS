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
    /// Data class for opening location with full XYZ coordinates
    /// </summary>
    public class OpeningLocation
    {
        public int ElementId { get; set; }
        public string Category { get; set; }  // Door, Window, Generic Opening
        public string TypeName { get; set; }
        public double CenterX { get; set; }  // mm
        public double CenterY { get; set; }  // mm
        public double CenterZ { get; set; }  // mm (from level)
        public double Width { get; set; }    // mm
        public double Height { get; set; }   // mm
        public int HostWallId { get; set; }
    }

    /// <summary>
    /// Data class for storing opening dimension information used in AnalyzeWallOpenings
    /// </summary>
    internal class OpeningDimensionInfo
    {
        public int ElementId { get; set; }
        public string TypeName { get; set; }
        public double WidthMm { get; set; }
        public double HeightMm { get; set; }
        public double? SillHeightMm { get; set; }  // Only for windows
        public string OpeningCategory { get; set; }  // "Door", "Window", "Generic"

        /// <summary>
        /// Returns formatted dimension string (e.g., "900x2100mm")
        /// </summary>
        public string GetDimensionString()
        {
            if (WidthMm > 0 && HeightMm > 0)
            {
                return $"{WidthMm:F0}x{HeightMm:F0}mm";
            }
            return "Unknown dimensions";
        }

        /// <summary>
        /// Returns detailed dimension string with type name
        /// </summary>
        public string GetDetailedString()
        {
            var dimStr = GetDimensionString();
            if (SillHeightMm.HasValue && SillHeightMm.Value > 0)
            {
                return $"{TypeName}: {dimStr} (sill: {SillHeightMm.Value:F0}mm)";
            }
            return $"{TypeName}: {dimStr}";
        }
    }

    /// <summary>
    /// Data class for wall opening analysis results including dimensions
    /// </summary>
    internal class WallOpeningAnalysisResult
    {
        public Wall Wall { get; set; }
        public double WallLengthMm { get; set; }
        public List<OpeningDimensionInfo> Doors { get; set; } = new List<OpeningDimensionInfo>();
        public List<OpeningDimensionInfo> Windows { get; set; } = new List<OpeningDimensionInfo>();
        public List<OpeningDimensionInfo> GenericOpenings { get; set; } = new List<OpeningDimensionInfo>();

        public int TotalOpenings => Doors.Count + Windows.Count + GenericOpenings.Count;

        /// <summary>
        /// Returns a summary string of dimensions for all openings in this wall
        /// Example: "2 doors: 900x2100mm, 800x2100mm | 1 window: 1200x1500mm"
        /// </summary>
        public string GetDimensionsSummary()
        {
            var parts = new List<string>();

            if (Doors.Count > 0)
            {
                var doorDims = Doors.Select(d => d.GetDimensionString()).ToList();
                parts.Add($"{Doors.Count} door(s): {string.Join(", ", doorDims)}");
            }

            if (Windows.Count > 0)
            {
                var windowDims = Windows.Select(w => w.GetDimensionString()).ToList();
                parts.Add($"{Windows.Count} window(s): {string.Join(", ", windowDims)}");
            }

            if (GenericOpenings.Count > 0)
            {
                var genericDims = GenericOpenings.Select(g => g.GetDimensionString()).ToList();
                parts.Add($"{GenericOpenings.Count} generic opening(s): {string.Join(", ", genericDims)}");
            }

            return string.Join(" | ", parts);
        }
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
        /// Get opening locations with XYZ coordinates for placing doors/windows at those locations.
        /// Returns JSON with center point of each opening detected in walls.
        /// </summary>
        public string GetOpeningLocations(string wallId = null, string levelName = null)
        {
            try
            {
                var openings = new List<OpeningLocation>();
                IEnumerable<Wall> walls;

                // Get walls to analyze
                if (!string.IsNullOrEmpty(wallId))
                {
                    // Single wall
                    if (!long.TryParse(wallId, out long wallIdValue))
                        return $"{{\"error\": \"Invalid wall ID '{wallId}'\"}}";

                    var wall = _doc.GetElement(new ElementId(wallIdValue)) as Wall;
                    if (wall == null)
                        return $"{{\"error\": \"Wall with ID {wallId} not found\"}}";

                    walls = new[] { wall };
                }
                else if (!string.IsNullOrEmpty(levelName))
                {
                    // All walls on a level
                    var level = new FilteredElementCollector(_doc)
                        .OfClass(typeof(Level))
                        .Cast<Level>()
                        .FirstOrDefault(l => l.Name.Equals(levelName, StringComparison.OrdinalIgnoreCase));

                    if (level == null)
                        return $"{{\"error\": \"Level '{levelName}' not found\"}}";

                    walls = new FilteredElementCollector(_doc)
                        .OfClass(typeof(Wall))
                        .WhereElementIsNotElementType()
                        .WherePasses(new ElementLevelFilter(level.Id))
                        .Cast<Wall>();
                }
                else
                {
                    return "{\"error\": \"Must specify either wallId or levelName\"}";
                }

                foreach (var wall in walls)
                {
                    int hostWallId = (int)wall.Id.Value;

                    // Get geometric openings (holes in wall face)
                    var geometricOpenings = DetectGeometricOpeningsWithLocation(wall);
                    foreach (var geoOpening in geometricOpenings)
                    {
                        geoOpening.HostWallId = hostWallId;
                        openings.Add(geoOpening);
                    }

                    // Also get existing doors/windows for completeness
                    var doors = GetHostedElements(wall, BuiltInCategory.OST_Doors);
                    foreach (var door in doors)
                    {
                        var loc = GetElementLocation(door);
                        if (loc != null)
                        {
                            loc.HostWallId = hostWallId;
                            loc.Category = "Door";
                            openings.Add(loc);
                        }
                    }

                    var windows = GetHostedElements(wall, BuiltInCategory.OST_Windows);
                    foreach (var window in windows)
                    {
                        var loc = GetElementLocation(window);
                        if (loc != null)
                        {
                            loc.HostWallId = hostWallId;
                            loc.Category = "Window";
                            openings.Add(loc);
                        }
                    }
                }

                // Build JSON response
                var sb = new StringBuilder();
                sb.AppendLine("{");
                sb.AppendLine($"  \"count\": {openings.Count},");
                sb.AppendLine("  \"openings\": [");

                for (int i = 0; i < openings.Count; i++)
                {
                    var o = openings[i];
                    sb.AppendLine("    {");
                    sb.AppendLine($"      \"elementId\": {o.ElementId},");
                    sb.AppendLine($"      \"category\": \"{o.Category}\",");
                    sb.AppendLine($"      \"typeName\": \"{o.TypeName}\",");
                    sb.AppendLine($"      \"centerX\": {o.CenterX:F1},");
                    sb.AppendLine($"      \"centerY\": {o.CenterY:F1},");
                    sb.AppendLine($"      \"centerZ\": {o.CenterZ:F1},");
                    sb.AppendLine($"      \"width\": {o.Width:F1},");
                    sb.AppendLine($"      \"height\": {o.Height:F1},");
                    sb.AppendLine($"      \"hostWallId\": {o.HostWallId}");
                    sb.Append("    }");
                    if (i < openings.Count - 1) sb.Append(",");
                    sb.AppendLine();
                }

                sb.AppendLine("  ]");
                sb.AppendLine("}");

                return sb.ToString();
            }
            catch (Exception ex)
            {
                return $"{{\"error\": \"{ex.Message.Replace("\"", "'")}\"}}";
            }
        }

        /// <summary>
        /// Gets location info from an element (door/window)
        /// </summary>
        private OpeningLocation GetElementLocation(FamilyInstance element)
        {
            try
            {
                if (element.Location is LocationPoint locPoint)
                {
                    var point = locPoint.Point;

                    // Get dimensions
                    double width = 0, height = 0;
                    var isDoor = element.Category?.Id.Value == (int)BuiltInCategory.OST_Doors;

                    if (isDoor)
                    {
                        var widthParam = element.get_Parameter(BuiltInParameter.DOOR_WIDTH);
                        var heightParam = element.get_Parameter(BuiltInParameter.DOOR_HEIGHT);
                        width = widthParam?.AsDouble() ?? 0;
                        height = heightParam?.AsDouble() ?? 0;
                    }
                    else
                    {
                        var widthParam = element.get_Parameter(BuiltInParameter.WINDOW_WIDTH);
                        var heightParam = element.get_Parameter(BuiltInParameter.WINDOW_HEIGHT);
                        width = widthParam?.AsDouble() ?? 0;
                        height = heightParam?.AsDouble() ?? 0;
                    }

                    return new OpeningLocation
                    {
                        ElementId = (int)element.Id.Value,
                        TypeName = GetElementTypeName(element),
                        CenterX = point.X * 304.8,
                        CenterY = point.Y * 304.8,
                        CenterZ = point.Z * 304.8,
                        Width = width * 304.8,
                        Height = height * 304.8
                    };
                }
            }
            catch { }
            return null;
        }

        /// <summary>
        /// Detects geometric openings with full XYZ location
        /// </summary>
        private List<OpeningLocation> DetectGeometricOpeningsWithLocation(Wall wall)
        {
            var openings = new List<OpeningLocation>();

            try
            {
                var exteriorFaceRefs = HostObjectUtils.GetSideFaces(wall, ShellLayerType.Exterior);

                if (exteriorFaceRefs != null && exteriorFaceRefs.Count > 0)
                {
                    foreach (var faceRef in exteriorFaceRefs)
                    {
                        var face = wall.GetGeometryObjectFromReference(faceRef) as Face;

                        if (face != null)
                        {
                            var edgeLoops = face.EdgeLoops;

                            if (edgeLoops.Size > 1)
                            {
                                // Skip first loop (outer boundary), process holes
                                for (int i = 1; i < edgeLoops.Size; i++)
                                {
                                    var hole = edgeLoops.get_Item(i);
                                    var openingLoc = AnalyzeHoleBoundaryWithLocation(hole);
                                    if (openingLoc != null)
                                    {
                                        openings.Add(openingLoc);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch { }

            return openings;
        }

        /// <summary>
        /// Analyzes hole boundary and returns full location info
        /// </summary>
        private OpeningLocation AnalyzeHoleBoundaryWithLocation(EdgeArray edgeLoop)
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

                // Calculate dimensions and center in mm
                double width = Math.Max(maxX - minX, maxY - minY) * 304.8;
                double height = (maxZ - minZ) * 304.8;

                // Filter out tiny gaps
                if (width < 50 || height < 50) return null;

                double centerX = (minX + maxX) / 2 * 304.8;
                double centerY = (minY + maxY) / 2 * 304.8;
                double centerZ = (minZ + maxZ) / 2 * 304.8;

                return new OpeningLocation
                {
                    ElementId = 0,  // Geometric openings don't have element IDs
                    Category = "Generic Opening",
                    TypeName = ClassifyOpeningByDimensions(width, height),
                    CenterX = centerX,
                    CenterY = centerY,
                    CenterZ = centerZ,
                    Width = width,
                    Height = height
                };
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Analyze openings in all walls, or walls on a specific level.
        /// When includeDetails=true, returns full dimension information (width x height) for each opening.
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

                // Analyze each wall with full dimension extraction
                var wallsWithOpenings = new List<WallOpeningAnalysisResult>();
                var wallsWithoutOpenings = new List<(Wall wall, double length)>();

                foreach (var wall in walls)
                {
                    var analysisResult = AnalyzeWallOpeningsWithDimensions(wall, includeDetails);

                    if (analysisResult.TotalOpenings > 0)
                    {
                        wallsWithOpenings.Add(analysisResult);
                    }
                    else
                    {
                        wallsWithoutOpenings.Add((wall, analysisResult.WallLengthMm));
                    }
                }

                // Calculate totals
                int totalDoors = wallsWithOpenings.Sum(w => w.Doors.Count);
                int totalWindows = wallsWithOpenings.Sum(w => w.Windows.Count);
                int totalGeneric = wallsWithOpenings.Sum(w => w.GenericOpenings.Count);

                // Collect all dimensions for summary
                var allDoorDimensions = wallsWithOpenings.SelectMany(w => w.Doors).ToList();
                var allWindowDimensions = wallsWithOpenings.SelectMany(w => w.Windows).ToList();
                var allGenericDimensions = wallsWithOpenings.SelectMany(w => w.GenericOpenings).ToList();

                // Summary
                result.AppendLine($"SUMMARY:");
                result.AppendLine($"  Total Walls Analyzed: {walls.Count}");
                result.AppendLine($"  Walls with Openings: {wallsWithOpenings.Count}");
                result.AppendLine($"  Walls without Openings: {wallsWithoutOpenings.Count}");
                result.AppendLine($"  Total Doors: {totalDoors}");
                result.AppendLine($"  Total Windows: {totalWindows}");
                result.AppendLine($"  Total Generic Openings: {totalGeneric}");
                result.AppendLine();

                // Add dimension summary for all openings when includeDetails is true
                if (includeDetails && (totalDoors > 0 || totalWindows > 0 || totalGeneric > 0))
                {
                    result.AppendLine("DIMENSIONS SUMMARY (Width x Height):");
                    result.AppendLine("------------------------------------");

                    if (allDoorDimensions.Count > 0)
                    {
                        // Group doors by dimension for a cleaner summary
                        var doorsByDimension = allDoorDimensions
                            .GroupBy(d => d.GetDimensionString())
                            .OrderByDescending(g => g.Count())
                            .ToList();

                        result.AppendLine($"  Doors ({totalDoors} total):");
                        foreach (var dimGroup in doorsByDimension)
                        {
                            result.AppendLine($"    - {dimGroup.Key}: {dimGroup.Count()} instance(s)");
                        }
                    }

                    if (allWindowDimensions.Count > 0)
                    {
                        var windowsByDimension = allWindowDimensions
                            .GroupBy(w => w.GetDimensionString())
                            .OrderByDescending(g => g.Count())
                            .ToList();

                        result.AppendLine($"  Windows ({totalWindows} total):");
                        foreach (var dimGroup in windowsByDimension)
                        {
                            result.AppendLine($"    - {dimGroup.Key}: {dimGroup.Count()} instance(s)");
                        }
                    }

                    if (allGenericDimensions.Count > 0)
                    {
                        var genericByDimension = allGenericDimensions
                            .GroupBy(g => g.GetDimensionString())
                            .OrderByDescending(grp => grp.Count())
                            .ToList();

                        result.AppendLine($"  Generic Openings ({totalGeneric} total):");
                        foreach (var dimGroup in genericByDimension)
                        {
                            result.AppendLine($"    - {dimGroup.Key}: {dimGroup.Count()} instance(s)");
                        }
                    }
                    result.AppendLine();
                }

                // Walls with openings - detailed output
                if (wallsWithOpenings.Count > 0)
                {
                    result.AppendLine($"WALLS WITH OPENINGS ({wallsWithOpenings.Count}):");
                    result.AppendLine("=====================================");
                    result.AppendLine();

                    var sortedWalls = wallsWithOpenings
                        .OrderByDescending(w => w.TotalOpenings)
                        .ToList();

                    foreach (var wallResult in sortedWalls)
                    {
                        var wall = wallResult.Wall;
                        result.AppendLine($"  Wall ID: {wall.Id.Value}");

                        if (includeDetails)
                        {
                            result.AppendLine($"    Type: {GetElementTypeName(wall)}");

                            var levelId = wall.LevelId;
                            var level = levelId != null && levelId != ElementId.InvalidElementId
                                ? _doc.GetElement(levelId) as Level
                                : null;
                            result.AppendLine($"    Level: {level?.Name ?? "Unknown"}");
                            result.AppendLine($"    Wall Length: {wallResult.WallLengthMm:F0}mm");

                            // Show dimension summary for this wall
                            result.AppendLine($"    Opening Dimensions: {wallResult.GetDimensionsSummary()}");

                            // List individual openings with their dimensions
                            if (wallResult.Doors.Count > 0)
                            {
                                result.AppendLine($"    Doors ({wallResult.Doors.Count}):");
                                foreach (var door in wallResult.Doors)
                                {
                                    result.AppendLine($"      - ID {door.ElementId}: {door.GetDimensionString()} ({door.TypeName})");
                                }
                            }

                            if (wallResult.Windows.Count > 0)
                            {
                                result.AppendLine($"    Windows ({wallResult.Windows.Count}):");
                                foreach (var window in wallResult.Windows)
                                {
                                    var sillInfo = window.SillHeightMm.HasValue && window.SillHeightMm.Value > 0
                                        ? $", sill: {window.SillHeightMm.Value:F0}mm"
                                        : "";
                                    result.AppendLine($"      - ID {window.ElementId}: {window.GetDimensionString()}{sillInfo} ({window.TypeName})");
                                }
                            }

                            if (wallResult.GenericOpenings.Count > 0)
                            {
                                result.AppendLine($"    Generic Openings ({wallResult.GenericOpenings.Count}):");
                                foreach (var generic in wallResult.GenericOpenings)
                                {
                                    result.AppendLine($"      - ID {generic.ElementId}: {generic.GetDimensionString()} ({generic.TypeName})");
                                }
                            }

                            if (wallResult.WallLengthMm > 0)
                            {
                                double openingDensity = wallResult.TotalOpenings / (wallResult.WallLengthMm / 1000.0);
                                result.AppendLine($"    Opening Density: {openingDensity:F2} openings/meter");
                            }
                        }
                        else
                        {
                            // Brief output without full details but still show dimension summary
                            result.AppendLine($"    Openings: {wallResult.GetDimensionsSummary()}");
                        }

                        result.AppendLine();
                    }
                }

                // Walls without openings
                if (wallsWithoutOpenings.Count > 0)
                {
                    result.AppendLine($"WALLS WITHOUT OPENINGS ({wallsWithoutOpenings.Count}):");
                    result.AppendLine("=========================================");
                    result.AppendLine();

                    double totalLengthNoOpenings = wallsWithoutOpenings.Sum(w => w.length);
                    result.AppendLine($"  Total Length: {totalLengthNoOpenings:F0}mm ({totalLengthNoOpenings / 1000:F1}m)");
                    result.AppendLine();

                    if (includeDetails)
                    {
                        foreach (var (wall, length) in wallsWithoutOpenings.Take(10))
                        {
                            result.AppendLine($"  Wall ID: {wall.Id.Value}");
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
        /// Analyzes a single wall and extracts all opening dimensions.
        /// Uses the same dimension extraction logic as GetWallOpenings for consistency.
        /// </summary>
        private WallOpeningAnalysisResult AnalyzeWallOpeningsWithDimensions(Wall wall, bool extractDimensions)
        {
            var result = new WallOpeningAnalysisResult { Wall = wall };

            // Get wall length
            var wallLocation = wall.Location as LocationCurve;
            if (wallLocation != null)
            {
                result.WallLengthMm = wallLocation.Curve.Length * 304.8; // to mm
            }

            // Get doors with dimensions
            var doors = GetHostedElements(wall, BuiltInCategory.OST_Doors);
            foreach (var door in doors)
            {
                var doorInfo = new OpeningDimensionInfo
                {
                    ElementId = (int)door.Id.Value,
                    TypeName = GetElementTypeName(door),
                    OpeningCategory = "Door"
                };

                if (extractDimensions)
                {
                    // Extract door dimensions using DOOR_WIDTH and DOOR_HEIGHT (same as GetWallOpenings)
                    var widthParam = door.get_Parameter(BuiltInParameter.DOOR_WIDTH);
                    var heightParam = door.get_Parameter(BuiltInParameter.DOOR_HEIGHT);

                    if (widthParam != null && widthParam.HasValue)
                    {
                        doorInfo.WidthMm = widthParam.AsDouble() * 304.8; // Convert from feet to mm
                    }
                    if (heightParam != null && heightParam.HasValue)
                    {
                        doorInfo.HeightMm = heightParam.AsDouble() * 304.8; // Convert from feet to mm
                    }

                    // Fallback to bounding box if parameters not available
                    if (doorInfo.WidthMm <= 0 || doorInfo.HeightMm <= 0)
                    {
                        ExtractDimensionsFromBoundingBox(door, doorInfo);
                    }
                }

                result.Doors.Add(doorInfo);
            }

            // Get windows with dimensions
            var windows = GetHostedElements(wall, BuiltInCategory.OST_Windows);
            foreach (var window in windows)
            {
                var windowInfo = new OpeningDimensionInfo
                {
                    ElementId = (int)window.Id.Value,
                    TypeName = GetElementTypeName(window),
                    OpeningCategory = "Window"
                };

                if (extractDimensions)
                {
                    // Extract window dimensions using WINDOW_WIDTH and WINDOW_HEIGHT (same as GetWallOpenings)
                    var widthParam = window.get_Parameter(BuiltInParameter.WINDOW_WIDTH);
                    var heightParam = window.get_Parameter(BuiltInParameter.WINDOW_HEIGHT);
                    var sillParam = window.get_Parameter(BuiltInParameter.INSTANCE_SILL_HEIGHT_PARAM);

                    if (widthParam != null && widthParam.HasValue)
                    {
                        windowInfo.WidthMm = widthParam.AsDouble() * 304.8; // Convert from feet to mm
                    }
                    if (heightParam != null && heightParam.HasValue)
                    {
                        windowInfo.HeightMm = heightParam.AsDouble() * 304.8; // Convert from feet to mm
                    }
                    if (sillParam != null && sillParam.HasValue)
                    {
                        windowInfo.SillHeightMm = sillParam.AsDouble() * 304.8; // Convert from feet to mm
                    }

                    // Fallback to bounding box if parameters not available
                    if (windowInfo.WidthMm <= 0 || windowInfo.HeightMm <= 0)
                    {
                        ExtractDimensionsFromBoundingBox(window, windowInfo);
                    }
                }

                result.Windows.Add(windowInfo);
            }

            // Get generic openings with dimensions
            var genericOpeningElements = new List<Element>();

            // Method 1: FindInserts for generic Opening elements and wall cuts
            try
            {
                var inserts = wall.FindInserts(true, true, true, true);
                foreach (ElementId insertId in inserts)
                {
                    var insert = _doc.GetElement(insertId);
                    if (insert == null) continue;

                    // Skip doors and windows (already counted above)
                    var cat = insert.Category;
                    if (cat != null)
                    {
                        var catId = cat.Id.Value;
                        if (catId == (int)BuiltInCategory.OST_Doors ||
                            catId == (int)BuiltInCategory.OST_Windows)
                        {
                            continue;
                        }
                    }

                    genericOpeningElements.Add(insert);
                }
            }
            catch { }

            // Method 2: If FindInserts returned nothing, check for Opening elements by host
            if (genericOpeningElements.Count == 0 && result.Doors.Count == 0 && result.Windows.Count == 0)
            {
                try
                {
                    var openingElements = new FilteredElementCollector(_doc)
                        .OfClass(typeof(Opening))
                        .Cast<Opening>()
                        .Where(o => o.Host?.Id == wall.Id)
                        .ToList();
                    genericOpeningElements.AddRange(openingElements);
                }
                catch { }
            }

            // Extract dimensions for generic openings
            foreach (var element in genericOpeningElements)
            {
                var genericInfo = new OpeningDimensionInfo
                {
                    ElementId = (int)element.Id.Value,
                    TypeName = element.Category?.Name ?? "Generic Opening",
                    OpeningCategory = "Generic"
                };

                if (extractDimensions)
                {
                    ExtractGenericOpeningDimensions(element, genericInfo);
                }

                result.GenericOpenings.Add(genericInfo);
            }

            // Method 3: Geometry-based detection for Edit Profile and void cuts
            // Only if no other openings were found
            if (result.TotalOpenings == 0)
            {
                var geometricOpenings = DetectGeometricOpenings(wall);
                foreach (var geoOpening in geometricOpenings)
                {
                    var geoInfo = new OpeningDimensionInfo
                    {
                        ElementId = 0, // Geometric openings don't have element IDs
                        TypeName = geoOpening.Type,
                        WidthMm = geoOpening.Width,
                        HeightMm = geoOpening.Height,
                        OpeningCategory = "Geometric"
                    };
                    result.GenericOpenings.Add(geoInfo);
                }
            }

            return result;
        }

        /// <summary>
        /// Extracts dimensions from an element's bounding box as fallback
        /// </summary>
        private void ExtractDimensionsFromBoundingBox(Element element, OpeningDimensionInfo info)
        {
            try
            {
                var bbox = element.get_BoundingBox(null);
                if (bbox != null)
                {
                    // Width is the larger of X or Y extent (depending on wall orientation)
                    double xExtent = (bbox.Max.X - bbox.Min.X) * 304.8;
                    double yExtent = (bbox.Max.Y - bbox.Min.Y) * 304.8;
                    double zExtent = (bbox.Max.Z - bbox.Min.Z) * 304.8;

                    info.WidthMm = Math.Max(xExtent, yExtent);
                    info.HeightMm = zExtent;
                }
            }
            catch { }
        }

        /// <summary>
        /// Extracts dimensions for generic openings using Opening.BoundaryCurves or bounding box
        /// Same logic as GetWallOpenings for consistency
        /// </summary>
        private void ExtractGenericOpeningDimensions(Element element, OpeningDimensionInfo info)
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

                        info.WidthMm = Math.Max(maxX - minX, maxY - minY) * 304.8;
                        info.HeightMm = (maxZ - minZ) * 304.8;
                        return;
                    }
                }

                // Fallback to bounding box
                ExtractDimensionsFromBoundingBox(element, info);
            }
            catch
            {
                // If all else fails, try bounding box
                ExtractDimensionsFromBoundingBox(element, info);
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
