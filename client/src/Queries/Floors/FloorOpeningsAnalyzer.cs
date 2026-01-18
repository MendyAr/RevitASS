using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;

namespace Structor.Queries.Floors
{
    /// <summary>
    /// Data class for floor opening information
    /// </summary>
    internal class FloorOpeningInfo
    {
        public long ElementId { get; set; }
        public string OpeningType { get; set; }  // "Rectangular Opening", "Shaft Opening", "MEP Penetration", "Geometric Void"
        public string CategoryName { get; set; }
        public double WidthMm { get; set; }
        public double HeightMm { get; set; }  // For shaft openings, this is the depth/extent through floor
        public double AreaSqM { get; set; }
        public XYZ CenterPoint { get; set; }
        public string DetectionMethod { get; set; }

        public string GetDimensionString()
        {
            if (WidthMm > 0 && HeightMm > 0)
            {
                return $"{WidthMm:F0}x{HeightMm:F0}mm";
            }
            if (AreaSqM > 0)
            {
                return $"{AreaSqM:F2} m\u00b2";
            }
            return "Unknown dimensions";
        }
    }

    /// <summary>
    /// Data class for floor opening analysis results
    /// </summary>
    internal class FloorOpeningAnalysisResult
    {
        public Floor Floor { get; set; }
        public long FloorId { get; set; }
        public string FloorTypeName { get; set; }
        public string LevelName { get; set; }
        public double FloorAreaSqM { get; set; }
        public List<FloorOpeningInfo> Openings { get; set; } = new List<FloorOpeningInfo>();

        public int TotalOpenings => Openings.Count;

        public double TotalOpeningAreaSqM => Openings.Sum(o => o.AreaSqM);

        public string GetOpeningsSummary()
        {
            if (Openings.Count == 0) return "No openings";

            var byType = Openings.GroupBy(o => o.OpeningType)
                .Select(g => $"{g.Count()} {g.Key}(s)")
                .ToList();

            return string.Join(", ", byType);
        }
    }

    /// <summary>
    /// Provides methods for detecting and analyzing openings in floors.
    /// Detects:
    /// - Floor openings (voids cut into floor slabs) via BuiltInCategory.OST_FloorOpening
    /// - Shaft openings that pass through floors via BuiltInCategory.OST_ShaftOpening
    /// - Generic openings using floor.FindInserts()
    /// - Opening class elements with floor as host
    /// - Geometric voids detected via face edge loop analysis
    /// </summary>
    public class FloorOpeningsAnalyzer
    {
        private readonly Document _doc;

        // Minimum opening size in mm to filter out tiny gaps
        private const double MIN_OPENING_SIZE_MM = 50;

        public FloorOpeningsAnalyzer(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Analyzes all floor openings in the project or on a specific level.
        /// Detects rectangular openings, shaft openings, MEP penetrations, and geometric voids.
        /// </summary>
        /// <param name="levelName">Optional level name to filter floors</param>
        /// <param name="includeDetails">Whether to include detailed opening information</param>
        /// <param name="maxResults">Maximum number of floors to return</param>
        /// <returns>Analysis results as formatted string</returns>
        public string AnalyzeFloorOpenings(string levelName = null, bool includeDetails = true, int maxResults = 100)
        {
            try
            {
                var result = new StringBuilder();
                result.AppendLine("=== FLOOR OPENINGS ANALYSIS (ניתוח פתחים ברצפות) ===");
                result.AppendLine();

                Level filterLevel = null;
                if (!string.IsNullOrEmpty(levelName))
                {
                    filterLevel = FindLevelByName(levelName);
                    if (filterLevel == null)
                    {
                        return $"Error: Level '{levelName}' not found. Available levels: {GetAvailableLevelNames()}";
                    }
                    result.AppendLine($"Level filter: {levelName}");
                    result.AppendLine();
                }

                // Collect all floors
                var floorsCollector = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Floor))
                    .WhereElementIsNotElementType();

                if (filterLevel != null)
                {
                    floorsCollector = floorsCollector.WherePasses(new ElementLevelFilter(filterLevel.Id));
                }

                var floors = floorsCollector.Cast<Floor>().ToList();

                if (floors.Count == 0)
                {
                    return filterLevel != null
                        ? $"No floors found on level '{levelName}'."
                        : "No floors found in the project.";
                }

                result.AppendLine($"Analyzing {floors.Count} floor(s)...");
                result.AppendLine();

                // Pre-collect shaft openings for intersection checking
                var shaftOpenings = GetAllShaftOpenings();

                // Analyze each floor
                var floorsWithOpenings = new List<FloorOpeningAnalysisResult>();
                var floorsWithoutOpenings = new List<FloorOpeningAnalysisResult>();

                foreach (var floor in floors)
                {
                    var analysisResult = AnalyzeFloorOpeningsDetailed(floor, shaftOpenings);

                    if (analysisResult.TotalOpenings > 0)
                    {
                        floorsWithOpenings.Add(analysisResult);
                    }
                    else
                    {
                        floorsWithoutOpenings.Add(analysisResult);
                    }
                }

                // Calculate totals
                int totalOpenings = floorsWithOpenings.Sum(f => f.TotalOpenings);
                double totalOpeningArea = floorsWithOpenings.Sum(f => f.TotalOpeningAreaSqM);

                // Group by opening type for statistics
                var allOpenings = floorsWithOpenings.SelectMany(f => f.Openings).ToList();
                var byType = allOpenings.GroupBy(o => o.OpeningType).ToList();

                // Summary
                result.AppendLine("=== SUMMARY ===");
                result.AppendLine($"Total floors analyzed: {floors.Count}");
                result.AppendLine($"Floors with openings: {floorsWithOpenings.Count}");
                result.AppendLine($"Floors without openings: {floorsWithoutOpenings.Count}");
                result.AppendLine($"Total openings found: {totalOpenings}");
                result.AppendLine($"Total opening area: {totalOpeningArea:F2} m\u00b2");
                result.AppendLine();

                if (byType.Count > 0)
                {
                    result.AppendLine("Opening types breakdown:");
                    foreach (var typeGroup in byType.OrderByDescending(g => g.Count()))
                    {
                        double typeArea = typeGroup.Sum(o => o.AreaSqM);
                        result.AppendLine($"  - {typeGroup.Key}: {typeGroup.Count()} ({typeArea:F2} m\u00b2)");
                    }
                    result.AppendLine();
                }

                // Floors with openings - detailed output
                if (floorsWithOpenings.Count > 0)
                {
                    result.AppendLine($"=== FLOORS WITH OPENINGS ({floorsWithOpenings.Count}) ===");
                    result.AppendLine();

                    int displayCount = 0;
                    foreach (var floorResult in floorsWithOpenings
                        .OrderByDescending(f => f.TotalOpenings)
                        .Take(maxResults))
                    {
                        displayCount++;
                        result.AppendLine($"[{displayCount}] Floor ID: {floorResult.FloorId}");
                        result.AppendLine($"    Type: {floorResult.FloorTypeName}");
                        result.AppendLine($"    Level: {floorResult.LevelName}");
                        result.AppendLine($"    Floor Area: {floorResult.FloorAreaSqM:F2} m\u00b2");
                        result.AppendLine($"    Openings: {floorResult.GetOpeningsSummary()}");
                        result.AppendLine($"    Total Opening Area: {floorResult.TotalOpeningAreaSqM:F2} m\u00b2");

                        if (floorResult.FloorAreaSqM > 0)
                        {
                            double openingPercentage = (floorResult.TotalOpeningAreaSqM / floorResult.FloorAreaSqM) * 100;
                            result.AppendLine($"    Opening Ratio: {openingPercentage:F1}% of floor area");
                        }

                        if (includeDetails)
                        {
                            result.AppendLine();
                            result.AppendLine("    Opening Details:");

                            int openingIndex = 1;
                            foreach (var opening in floorResult.Openings)
                            {
                                result.AppendLine($"      [{openingIndex}] {opening.OpeningType}");
                                if (opening.ElementId > 0)
                                {
                                    result.AppendLine($"          Element ID: {opening.ElementId}");
                                }
                                if (!string.IsNullOrEmpty(opening.CategoryName))
                                {
                                    result.AppendLine($"          Category: {opening.CategoryName}");
                                }
                                result.AppendLine($"          Dimensions: {opening.GetDimensionString()}");
                                if (opening.AreaSqM > 0)
                                {
                                    result.AppendLine($"          Area: {opening.AreaSqM:F2} m\u00b2");
                                }
                                if (opening.CenterPoint != null)
                                {
                                    result.AppendLine($"          Location: ({opening.CenterPoint.X * 304.8:F0}, {opening.CenterPoint.Y * 304.8:F0}) mm");
                                }
                                result.AppendLine($"          Detection: {opening.DetectionMethod}");
                                openingIndex++;
                            }
                        }

                        result.AppendLine();
                    }

                    if (floorsWithOpenings.Count > maxResults)
                    {
                        result.AppendLine($"... and {floorsWithOpenings.Count - maxResults} more floors with openings");
                        result.AppendLine();
                    }
                }

                // Summary of floors without openings
                if (floorsWithoutOpenings.Count > 0 && includeDetails)
                {
                    result.AppendLine($"=== FLOORS WITHOUT OPENINGS ({floorsWithoutOpenings.Count}) ===");
                    double totalSolidArea = floorsWithoutOpenings.Sum(f => f.FloorAreaSqM);
                    result.AppendLine($"Total solid floor area: {totalSolidArea:F2} m\u00b2");
                    result.AppendLine();

                    // Show first 5 for reference
                    foreach (var floorResult in floorsWithoutOpenings.Take(5))
                    {
                        result.AppendLine($"  Floor ID: {floorResult.FloorId} - {floorResult.FloorTypeName} ({floorResult.LevelName})");
                    }

                    if (floorsWithoutOpenings.Count > 5)
                    {
                        result.AppendLine($"  ... and {floorsWithoutOpenings.Count - 5} more solid floors");
                    }
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error analyzing floor openings: {ex.Message}";
            }
        }

        /// <summary>
        /// Analyzes openings in a specific floor by ID.
        /// </summary>
        /// <param name="floorId">Floor element ID</param>
        /// <param name="includeDetails">Whether to include detailed information</param>
        /// <returns>Analysis results as formatted string</returns>
        public string GetFloorOpenings(string floorId, bool includeDetails = true)
        {
            try
            {
                if (!int.TryParse(floorId, out int floorIdInt))
                {
                    return $"Error: Invalid floor ID '{floorId}'. Must be a numeric ID.";
                }

                var floor = _doc.GetElement(new ElementId(floorIdInt)) as Floor;
                if (floor == null)
                {
                    return $"Error: Floor with ID {floorId} not found.";
                }

                var result = new StringBuilder();
                result.AppendLine($"=== OPENINGS IN FLOOR ID {floorId} ===");
                result.AppendLine();

                var shaftOpenings = GetAllShaftOpenings();
                var analysis = AnalyzeFloorOpeningsDetailed(floor, shaftOpenings);

                result.AppendLine($"Floor Type: {analysis.FloorTypeName}");
                result.AppendLine($"Level: {analysis.LevelName}");
                result.AppendLine($"Floor Area: {analysis.FloorAreaSqM:F2} m\u00b2");
                result.AppendLine();

                if (analysis.TotalOpenings == 0)
                {
                    result.AppendLine("No openings found in this floor.");
                    return result.ToString();
                }

                result.AppendLine($"Total Openings: {analysis.TotalOpenings}");
                result.AppendLine($"Total Opening Area: {analysis.TotalOpeningAreaSqM:F2} m\u00b2");

                if (analysis.FloorAreaSqM > 0)
                {
                    double openingPercentage = (analysis.TotalOpeningAreaSqM / analysis.FloorAreaSqM) * 100;
                    result.AppendLine($"Opening Ratio: {openingPercentage:F1}% of floor area");
                }
                result.AppendLine();

                result.AppendLine("=== OPENING DETAILS ===");
                result.AppendLine();

                int openingIndex = 1;
                foreach (var opening in analysis.Openings)
                {
                    result.AppendLine($"[{openingIndex}] {opening.OpeningType}");
                    if (opening.ElementId > 0)
                    {
                        result.AppendLine($"    Element ID: {opening.ElementId}");
                    }
                    if (!string.IsNullOrEmpty(opening.CategoryName))
                    {
                        result.AppendLine($"    Category: {opening.CategoryName}");
                    }

                    if (opening.WidthMm > 0 && opening.HeightMm > 0)
                    {
                        result.AppendLine($"    Width: {opening.WidthMm:F0} mm");
                        result.AppendLine($"    Height/Depth: {opening.HeightMm:F0} mm");
                    }
                    if (opening.AreaSqM > 0)
                    {
                        result.AppendLine($"    Area: {opening.AreaSqM:F2} m\u00b2");
                    }
                    if (opening.CenterPoint != null)
                    {
                        result.AppendLine($"    Location: ({opening.CenterPoint.X * 304.8:F0}, {opening.CenterPoint.Y * 304.8:F0}) mm from origin");
                    }
                    result.AppendLine($"    Detection Method: {opening.DetectionMethod}");

                    result.AppendLine();
                    openingIndex++;
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error getting floor openings: {ex.Message}";
            }
        }

        /// <summary>
        /// Performs detailed analysis of openings in a single floor using multiple detection methods.
        /// </summary>
        private FloorOpeningAnalysisResult AnalyzeFloorOpeningsDetailed(Floor floor, List<Element> shaftOpenings)
        {
            var result = new FloorOpeningAnalysisResult
            {
                Floor = floor,
                FloorId = floor.Id.Value,
                FloorTypeName = GetFloorTypeName(floor),
                LevelName = GetFloorLevelName(floor),
                FloorAreaSqM = GetFloorArea(floor)
            };

            var foundOpeningIds = new HashSet<long>();

            // Method 1: FindInserts - finds all elements inserted into the floor
            DetectOpeningsViaFindInserts(floor, result, foundOpeningIds);

            // Method 2: Floor Opening category elements (OST_FloorOpening)
            DetectFloorOpeningElements(floor, result, foundOpeningIds);

            // Method 3: Shaft openings that intersect this floor (OST_ShaftOpening)
            DetectShaftOpenings(floor, shaftOpenings, result, foundOpeningIds);

            // Method 4: Opening class elements with floor as host
            DetectOpeningClassElements(floor, result, foundOpeningIds);

            // Method 5: Geometry analysis - detect voids via face edge loops
            // Only if no openings found by other methods (to avoid duplicates)
            if (result.Openings.Count == 0)
            {
                DetectGeometricOpenings(floor, result);
            }

            return result;
        }

        /// <summary>
        /// Method 1: Uses floor.FindInserts() to find hosted elements and openings
        /// </summary>
        private void DetectOpeningsViaFindInserts(Floor floor, FloorOpeningAnalysisResult result, HashSet<long> foundIds)
        {
            try
            {
                // FindInserts(addRectOpenings, includeShadows, includeEmbeddedWalls, includeSharedEmbeddedInserts)
                var inserts = floor.FindInserts(true, false, false, true);

                foreach (ElementId insertId in inserts)
                {
                    if (foundIds.Contains(insertId.Value))
                        continue;

                    var element = _doc.GetElement(insertId);
                    if (element == null || !element.IsValidObject)
                        continue;

                    var category = element.Category;
                    if (category == null)
                        continue;

                    var catId = category.Id.Value;

                    // Skip floors themselves (can be returned by FindInserts in some cases)
                    if (catId == (int)BuiltInCategory.OST_Floors)
                        continue;

                    var openingInfo = new FloorOpeningInfo
                    {
                        ElementId = insertId.Value,
                        CategoryName = category.Name,
                        DetectionMethod = "FindInserts"
                    };

                    // Classify by category
                    if (catId == (int)BuiltInCategory.OST_FloorOpening)
                    {
                        openingInfo.OpeningType = "Rectangular Floor Opening";
                    }
                    else if (catId == (int)BuiltInCategory.OST_ShaftOpening)
                    {
                        openingInfo.OpeningType = "Shaft Opening";
                    }
                    else if (catId == (int)BuiltInCategory.OST_GenericModel)
                    {
                        openingInfo.OpeningType = "Generic Opening";
                    }
                    else
                    {
                        openingInfo.OpeningType = "Hosted Element";
                    }

                    // Extract dimensions from bounding box
                    ExtractDimensionsFromElement(element, openingInfo);

                    if (openingInfo.AreaSqM > 0 || openingInfo.WidthMm > MIN_OPENING_SIZE_MM)
                    {
                        result.Openings.Add(openingInfo);
                        foundIds.Add(insertId.Value);
                    }
                }
            }
            catch
            {
                // FindInserts may fail for certain floor types
            }
        }

        /// <summary>
        /// Method 2: Finds floor opening elements (BuiltInCategory.OST_FloorOpening) associated with this floor
        /// </summary>
        private void DetectFloorOpeningElements(Floor floor, FloorOpeningAnalysisResult result, HashSet<long> foundIds)
        {
            try
            {
                // Get floor's bounding box for intersection check
                var floorBBox = floor.get_BoundingBox(null);
                if (floorBBox == null)
                    return;

                // Get all floor opening elements
                var floorOpenings = new FilteredElementCollector(_doc)
                    .OfCategory(BuiltInCategory.OST_FloorOpening)
                    .WhereElementIsNotElementType()
                    .ToList();

                foreach (var opening in floorOpenings)
                {
                    if (foundIds.Contains(opening.Id.Value))
                        continue;

                    // Check if this opening intersects with our floor
                    var openingBBox = opening.get_BoundingBox(null);
                    if (openingBBox == null)
                        continue;

                    if (!BoundingBoxesIntersect(floorBBox, openingBBox))
                        continue;

                    // Check Z overlap more precisely
                    if (!ZRangesOverlap(floorBBox.Min.Z, floorBBox.Max.Z, openingBBox.Min.Z, openingBBox.Max.Z))
                        continue;

                    var openingInfo = new FloorOpeningInfo
                    {
                        ElementId = opening.Id.Value,
                        OpeningType = "Rectangular Floor Opening",
                        CategoryName = "Floor Openings",
                        DetectionMethod = "OST_FloorOpening category"
                    };

                    ExtractDimensionsFromElement(opening, openingInfo);

                    if (openingInfo.AreaSqM > 0 || openingInfo.WidthMm > MIN_OPENING_SIZE_MM)
                    {
                        result.Openings.Add(openingInfo);
                        foundIds.Add(opening.Id.Value);
                    }
                }
            }
            catch
            {
                // Category may not exist in some templates
            }
        }

        /// <summary>
        /// Method 3: Finds shaft openings that pass through this floor
        /// </summary>
        private void DetectShaftOpenings(Floor floor, List<Element> shaftOpenings, FloorOpeningAnalysisResult result, HashSet<long> foundIds)
        {
            if (shaftOpenings == null || shaftOpenings.Count == 0)
                return;

            try
            {
                var floorBBox = floor.get_BoundingBox(null);
                if (floorBBox == null)
                    return;

                foreach (var shaft in shaftOpenings)
                {
                    if (foundIds.Contains(shaft.Id.Value))
                        continue;

                    var shaftBBox = shaft.get_BoundingBox(null);
                    if (shaftBBox == null)
                        continue;

                    // Check XY overlap and Z range overlap
                    if (!BoundingBoxesOverlapXY(floorBBox, shaftBBox))
                        continue;

                    if (!ZRangesOverlap(floorBBox.Min.Z, floorBBox.Max.Z, shaftBBox.Min.Z, shaftBBox.Max.Z))
                        continue;

                    var openingInfo = new FloorOpeningInfo
                    {
                        ElementId = shaft.Id.Value,
                        OpeningType = "Shaft Opening",
                        CategoryName = "Shaft Openings",
                        DetectionMethod = "OST_ShaftOpening intersection"
                    };

                    ExtractDimensionsFromElement(shaft, openingInfo);

                    if (openingInfo.AreaSqM > 0 || openingInfo.WidthMm > MIN_OPENING_SIZE_MM)
                    {
                        result.Openings.Add(openingInfo);
                        foundIds.Add(shaft.Id.Value);
                    }
                }
            }
            catch
            {
                // Shaft detection failed
            }
        }

        /// <summary>
        /// Method 4: Finds Opening class elements that have this floor as host
        /// </summary>
        private void DetectOpeningClassElements(Floor floor, FloorOpeningAnalysisResult result, HashSet<long> foundIds)
        {
            try
            {
                var openingElements = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Opening))
                    .Cast<Opening>()
                    .Where(o => o.Host != null && o.Host.Id == floor.Id)
                    .ToList();

                foreach (var opening in openingElements)
                {
                    if (foundIds.Contains(opening.Id.Value))
                        continue;

                    var openingInfo = new FloorOpeningInfo
                    {
                        ElementId = opening.Id.Value,
                        OpeningType = opening.IsRectBoundary ? "Rectangular Opening" : "Custom Opening",
                        CategoryName = opening.Category?.Name ?? "Opening",
                        DetectionMethod = "Opening class (hosted)"
                    };

                    // Try to get dimensions from Opening.BoundaryCurves
                    ExtractDimensionsFromOpening(opening, openingInfo);

                    if (openingInfo.AreaSqM > 0 || openingInfo.WidthMm > MIN_OPENING_SIZE_MM)
                    {
                        result.Openings.Add(openingInfo);
                        foundIds.Add(opening.Id.Value);
                    }
                }
            }
            catch
            {
                // Opening class detection failed
            }
        }

        /// <summary>
        /// Method 5: Geometry-based detection - analyzes floor's top face for holes via edge loops
        /// </summary>
        private void DetectGeometricOpenings(Floor floor, FloorOpeningAnalysisResult result)
        {
            try
            {
                var geomOptions = new Options
                {
                    ComputeReferences = false,
                    DetailLevel = ViewDetailLevel.Medium
                };

                var geomElem = floor.get_Geometry(geomOptions);
                if (geomElem == null)
                    return;

                foreach (var geomObj in geomElem)
                {
                    var solid = geomObj as Solid;
                    if (solid == null || solid.Volume < 0.001)
                        continue;

                    foreach (Face face in solid.Faces)
                    {
                        // Look for top face (normal pointing upward)
                        if (face is PlanarFace planarFace)
                        {
                            XYZ normal = planarFace.FaceNormal;

                            // Check if this is a top face (Z component > 0.9 for nearly horizontal)
                            if (normal.Z > 0.9)
                            {
                                var edgeLoops = face.EdgeLoops;

                                // First loop = outer boundary, additional loops = holes/openings
                                if (edgeLoops.Size > 1)
                                {
                                    for (int i = 1; i < edgeLoops.Size; i++)
                                    {
                                        var hole = edgeLoops.get_Item(i);
                                        var openingInfo = AnalyzeHoleBoundary(hole);

                                        if (openingInfo != null &&
                                            (openingInfo.AreaSqM > 0 || openingInfo.WidthMm > MIN_OPENING_SIZE_MM))
                                        {
                                            result.Openings.Add(openingInfo);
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
                // Geometry analysis failed
            }
        }

        /// <summary>
        /// Analyzes an edge loop (hole boundary) and extracts opening information
        /// </summary>
        private FloorOpeningInfo AnalyzeHoleBoundary(EdgeArray edgeLoop)
        {
            try
            {
                double minX = double.MaxValue, maxX = double.MinValue;
                double minY = double.MaxValue, maxY = double.MinValue;
                double minZ = double.MaxValue, maxZ = double.MinValue;

                var points = new List<XYZ>();

                foreach (Edge edge in edgeLoop)
                {
                    var curve = edge.AsCurve();
                    var start = curve.GetEndPoint(0);
                    var end = curve.GetEndPoint(1);

                    points.Add(start);
                    points.Add(end);

                    minX = Math.Min(minX, Math.Min(start.X, end.X));
                    maxX = Math.Max(maxX, Math.Max(start.X, end.X));
                    minY = Math.Min(minY, Math.Min(start.Y, end.Y));
                    maxY = Math.Max(maxY, Math.Max(start.Y, end.Y));
                    minZ = Math.Min(minZ, Math.Min(start.Z, end.Z));
                    maxZ = Math.Max(maxZ, Math.Max(start.Z, end.Z));
                }

                // Calculate dimensions in mm
                double widthFt = maxX - minX;
                double heightFt = maxY - minY;
                double widthMm = widthFt * 304.8;
                double heightMm = heightFt * 304.8;

                // Use larger dimension as width
                if (heightMm > widthMm)
                {
                    var temp = widthMm;
                    widthMm = heightMm;
                    heightMm = temp;
                }

                // Calculate area in m^2
                double areaSqFt = widthFt * heightFt;
                double areaSqM = areaSqFt * 0.092903;

                // Filter out tiny gaps
                if (widthMm < MIN_OPENING_SIZE_MM && heightMm < MIN_OPENING_SIZE_MM)
                    return null;

                // Center point
                var centerPoint = new XYZ((minX + maxX) / 2, (minY + maxY) / 2, (minZ + maxZ) / 2);

                return new FloorOpeningInfo
                {
                    ElementId = 0, // Geometric openings don't have element IDs
                    OpeningType = ClassifyOpeningByDimensions(widthMm, heightMm),
                    CategoryName = "Geometric Void",
                    WidthMm = widthMm,
                    HeightMm = heightMm,
                    AreaSqM = areaSqM,
                    CenterPoint = centerPoint,
                    DetectionMethod = "Geometry face analysis"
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
            double maxDim = Math.Max(widthMm, heightMm);
            double minDim = Math.Min(widthMm, heightMm);

            // Shaft opening: typically square-ish or rectangular, various sizes
            if (maxDim > 500 && minDim > 500)
                return "Floor Void";

            // MEP penetration: typically smaller and circular-ish
            if (maxDim < 500 && minDim > 50)
                return "MEP Penetration";

            // Small opening
            if (maxDim < 200)
                return "Small Penetration";

            return "Geometric Void";
        }

        /// <summary>
        /// Extracts dimensions from an element's bounding box
        /// </summary>
        private void ExtractDimensionsFromElement(Element element, FloorOpeningInfo info)
        {
            try
            {
                var bbox = element.get_BoundingBox(null);
                if (bbox == null)
                    return;

                double xExtent = bbox.Max.X - bbox.Min.X;
                double yExtent = bbox.Max.Y - bbox.Min.Y;
                double zExtent = bbox.Max.Z - bbox.Min.Z;

                // For floor openings, width/height are in XY plane
                info.WidthMm = Math.Max(xExtent, yExtent) * 304.8;
                info.HeightMm = Math.Min(xExtent, yExtent) * 304.8;
                info.AreaSqM = xExtent * yExtent * 0.092903;
                info.CenterPoint = new XYZ(
                    (bbox.Min.X + bbox.Max.X) / 2,
                    (bbox.Min.Y + bbox.Max.Y) / 2,
                    (bbox.Min.Z + bbox.Max.Z) / 2
                );
            }
            catch
            {
                // Bounding box extraction failed
            }
        }

        /// <summary>
        /// Extracts dimensions from an Opening element's boundary curves
        /// </summary>
        private void ExtractDimensionsFromOpening(Opening opening, FloorOpeningInfo info)
        {
            try
            {
                if (opening.IsRectBoundary)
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
                        info.HeightMm = Math.Min(maxX - minX, maxY - minY) * 304.8;
                        info.AreaSqM = (maxX - minX) * (maxY - minY) * 0.092903;
                        info.CenterPoint = new XYZ((minX + maxX) / 2, (minY + maxY) / 2, (minZ + maxZ) / 2);
                        return;
                    }
                }

                // Fallback to bounding box
                ExtractDimensionsFromElement(opening, info);
            }
            catch
            {
                ExtractDimensionsFromElement(opening, info);
            }
        }

        /// <summary>
        /// Gets all shaft openings in the document for intersection checking
        /// </summary>
        private List<Element> GetAllShaftOpenings()
        {
            try
            {
                return new FilteredElementCollector(_doc)
                    .OfCategory(BuiltInCategory.OST_ShaftOpening)
                    .WhereElementIsNotElementType()
                    .ToList();
            }
            catch
            {
                return new List<Element>();
            }
        }

        /// <summary>
        /// Checks if two bounding boxes intersect (full 3D intersection)
        /// </summary>
        private bool BoundingBoxesIntersect(BoundingBoxXYZ box1, BoundingBoxXYZ box2)
        {
            return box1.Min.X <= box2.Max.X && box1.Max.X >= box2.Min.X &&
                   box1.Min.Y <= box2.Max.Y && box1.Max.Y >= box2.Min.Y &&
                   box1.Min.Z <= box2.Max.Z && box1.Max.Z >= box2.Min.Z;
        }

        /// <summary>
        /// Checks if two bounding boxes overlap in XY plane
        /// </summary>
        private bool BoundingBoxesOverlapXY(BoundingBoxXYZ box1, BoundingBoxXYZ box2)
        {
            return box1.Min.X <= box2.Max.X && box1.Max.X >= box2.Min.X &&
                   box1.Min.Y <= box2.Max.Y && box1.Max.Y >= box2.Min.Y;
        }

        /// <summary>
        /// Checks if two Z ranges overlap
        /// </summary>
        private bool ZRangesOverlap(double min1, double max1, double min2, double max2)
        {
            return min1 <= max2 && max1 >= min2;
        }

        /// <summary>
        /// Gets the type name of a floor
        /// </summary>
        private string GetFloorTypeName(Floor floor)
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
        /// Gets the level name for a floor
        /// </summary>
        private string GetFloorLevelName(Floor floor)
        {
            try
            {
                var levelParam = floor.get_Parameter(BuiltInParameter.LEVEL_PARAM);
                if (levelParam != null && levelParam.HasValue)
                {
                    var level = _doc.GetElement(levelParam.AsElementId()) as Level;
                    return level?.Name ?? "Unknown Level";
                }
                return "Unknown Level";
            }
            catch
            {
                return "Unknown Level";
            }
        }

        /// <summary>
        /// Gets the area of a floor in square meters
        /// </summary>
        private double GetFloorArea(Floor floor)
        {
            try
            {
                var areaParam = floor.LookupParameter("Area");
                if (areaParam != null && areaParam.HasValue)
                {
                    // Convert from sq ft to sq meters
                    return areaParam.AsDouble() * 0.092903;
                }
                return 0;
            }
            catch
            {
                return 0;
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

        /// <summary>
        /// Finds floors with multiple SEPARATE boundary loops (רצפות מרובות לולאות נפרדות).
        /// These are floors where the sketch contains two or more disconnected boundary loops
        /// that are NOT nested (not one inside another), creating multiple "islands" or regions.
        ///
        /// DIFFERENT FROM openings: Openings have one loop INSIDE another (hole).
        /// Multi-loop floors have loops SIDE BY SIDE (separate regions).
        /// </summary>
        public string FindMultiLoopFloors(string levelName = null, bool includeDetails = true, int maxResults = 50)
        {
            try
            {
                var result = new StringBuilder();
                result.AppendLine("=== MULTI-LOOP FLOORS ANALYSIS (רצפות מרובות לולאות נפרדות) ===");
                result.AppendLine();
                result.AppendLine("Definition: Floors with multiple SEPARATE boundary loops in their sketch,");
                result.AppendLine("creating multiple 'islands' or regions within a single floor element.");
                result.AppendLine("(Different from openings - these loops are SIDE BY SIDE, not nested)");
                result.AppendLine();

                Level filterLevel = null;
                if (!string.IsNullOrEmpty(levelName))
                {
                    filterLevel = FindLevelByName(levelName);
                    if (filterLevel == null)
                    {
                        return $"Error: Level '{levelName}' not found. Available levels: {GetAvailableLevelNames()}";
                    }
                    result.AppendLine($"Level filter: {levelName}");
                    result.AppendLine();
                }

                // Collect all floors
                var floorsCollector = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Floor))
                    .WhereElementIsNotElementType();

                if (filterLevel != null)
                {
                    floorsCollector = floorsCollector.WherePasses(new ElementLevelFilter(filterLevel.Id));
                }

                var floors = floorsCollector.Cast<Floor>().ToList();

                if (floors.Count == 0)
                {
                    return filterLevel != null
                        ? $"No floors found on level '{levelName}'."
                        : "No floors found in the project.";
                }

                result.AppendLine($"Analyzing {floors.Count} floor(s)...");
                result.AppendLine();

                var multiLoopFloors = new List<(Floor floor, int loopCount, List<LoopInfo> loops)>();
                var singleLoopFloors = 0;

                foreach (var floor in floors)
                {
                    var loopAnalysis = AnalyzeFloorBoundaryLoops(floor);

                    if (loopAnalysis.separateLoops.Count > 1)
                    {
                        multiLoopFloors.Add((floor, loopAnalysis.separateLoops.Count, loopAnalysis.separateLoops));
                    }
                    else
                    {
                        singleLoopFloors++;
                    }
                }

                // Summary
                result.AppendLine("=== SUMMARY ===");
                result.AppendLine($"Total floors analyzed: {floors.Count}");
                result.AppendLine($"Floors with SINGLE boundary loop (normal): {singleLoopFloors}");
                result.AppendLine($"Floors with MULTIPLE SEPARATE loops (multi-island): {multiLoopFloors.Count}");
                result.AppendLine();

                if (multiLoopFloors.Count == 0)
                {
                    result.AppendLine("✓ No multi-loop floors found!");
                    result.AppendLine();
                    result.AppendLine("All floors have single continuous boundary loops (normal configuration).");
                    return result.ToString();
                }

                result.AppendLine($"⚠ Found {multiLoopFloors.Count} MULTI-LOOP FLOOR(S):");
                result.AppendLine();

                int displayCount = 0;
                foreach (var (floor, loopCount, loops) in multiLoopFloors.OrderByDescending(f => f.loopCount).Take(maxResults))
                {
                    displayCount++;
                    result.AppendLine($"[{displayCount}] Floor ID: {floor.Id.Value}");
                    result.AppendLine($"    Type: {GetFloorTypeName(floor)}");
                    result.AppendLine($"    Level: {GetFloorLevelName(floor)}");
                    result.AppendLine($"    Floor Area: {GetFloorArea(floor):F2} m²");
                    result.AppendLine($"    Separate Boundary Loops: {loopCount} (creating {loopCount} 'islands')");

                    if (includeDetails && loops.Count > 0)
                    {
                        result.AppendLine();
                        result.AppendLine("    Loop Details:");
                        int loopIndex = 1;
                        foreach (var loop in loops)
                        {
                            result.AppendLine($"      Loop {loopIndex}:");
                            result.AppendLine($"        Area: {loop.AreaSqM:F2} m²");
                            result.AppendLine($"        Perimeter: {loop.PerimeterM:F2} m");
                            result.AppendLine($"        Bounding Box: {loop.WidthM:F2}m x {loop.HeightM:F2}m");
                            result.AppendLine($"        Center: ({loop.CenterX:F2}m, {loop.CenterY:F2}m)");
                            loopIndex++;
                        }
                    }

                    result.AppendLine();
                }

                if (multiLoopFloors.Count > maxResults)
                {
                    result.AppendLine($"... and {multiLoopFloors.Count - maxResults} more multi-loop floors");
                    result.AppendLine();
                }

                result.AppendLine("=== RECOMMENDATION ===");
                result.AppendLine("Multi-loop floors may indicate modeling issues. Consider:");
                result.AppendLine("- Splitting into separate floor elements for cleaner model");
                result.AppendLine("- Verifying if this was intentional (unusual but sometimes valid)");
                result.AppendLine("- Checking for scheduling and area calculation accuracy");

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error finding multi-loop floors: {ex.Message}";
            }
        }

        /// <summary>
        /// Data class for storing loop information
        /// </summary>
        private class LoopInfo
        {
            public double AreaSqM { get; set; }
            public double PerimeterM { get; set; }
            public double MinX { get; set; }
            public double MaxX { get; set; }
            public double MinY { get; set; }
            public double MaxY { get; set; }
            public double WidthM => (MaxX - MinX) * 0.3048;
            public double HeightM => (MaxY - MinY) * 0.3048;
            public double CenterX => ((MinX + MaxX) / 2) * 0.3048;
            public double CenterY => ((MinY + MaxY) / 2) * 0.3048;
        }

        /// <summary>
        /// Analyzes floor boundary loops to find separate (non-nested) loops.
        /// Returns the list of separate boundary loops (excluding nested holes).
        /// </summary>
        private (List<LoopInfo> separateLoops, int totalLoops) AnalyzeFloorBoundaryLoops(Floor floor)
        {
            var separateLoops = new List<LoopInfo>();

            try
            {
                var geomOptions = new Options
                {
                    ComputeReferences = false,
                    DetailLevel = ViewDetailLevel.Medium
                };

                var geomElem = floor.get_Geometry(geomOptions);
                if (geomElem == null)
                    return (separateLoops, 0);

                // Collect all top faces and their edge loops
                var allTopFaceLoops = new List<(EdgeArray edgeLoop, LoopInfo info)>();

                foreach (var geomObj in geomElem)
                {
                    var solid = geomObj as Solid;
                    if (solid == null || solid.Volume < 0.001)
                        continue;

                    foreach (Face face in solid.Faces)
                    {
                        if (face is PlanarFace planarFace)
                        {
                            XYZ normal = planarFace.FaceNormal;

                            // Top face (normal pointing upward)
                            if (normal.Z > 0.9)
                            {
                                var edgeLoops = face.EdgeLoops;

                                // Collect ALL loops from this face
                                for (int i = 0; i < edgeLoops.Size; i++)
                                {
                                    var loop = edgeLoops.get_Item(i);
                                    var loopInfo = CalculateLoopInfo(loop);
                                    if (loopInfo != null)
                                    {
                                        allTopFaceLoops.Add((loop, loopInfo));
                                    }
                                }
                            }
                        }
                    }
                }

                if (allTopFaceLoops.Count <= 1)
                {
                    // Single loop or no loops - normal floor
                    if (allTopFaceLoops.Count == 1)
                    {
                        separateLoops.Add(allTopFaceLoops[0].info);
                    }
                    return (separateLoops, allTopFaceLoops.Count);
                }

                // Multiple loops found - determine which are separate vs nested
                // A loop is "nested" (an opening) if its bounding box is fully inside another loop
                // Separate loops have non-overlapping or partially overlapping bounding boxes

                var processedIndices = new HashSet<int>();

                for (int i = 0; i < allTopFaceLoops.Count; i++)
                {
                    if (processedIndices.Contains(i))
                        continue;

                    var loopA = allTopFaceLoops[i].info;
                    bool isNested = false;

                    for (int j = 0; j < allTopFaceLoops.Count; j++)
                    {
                        if (i == j || processedIndices.Contains(j))
                            continue;

                        var loopB = allTopFaceLoops[j].info;

                        // Check if loopA is FULLY inside loopB (nested/opening)
                        if (IsLoopFullyInside(loopA, loopB))
                        {
                            isNested = true;
                            break;
                        }
                    }

                    if (!isNested)
                    {
                        // This is a separate boundary loop (outer boundary of an "island")
                        separateLoops.Add(loopA);
                    }

                    processedIndices.Add(i);
                }

                return (separateLoops, allTopFaceLoops.Count);
            }
            catch
            {
                return (separateLoops, 0);
            }
        }

        /// <summary>
        /// Calculates information about a single edge loop
        /// </summary>
        private LoopInfo CalculateLoopInfo(EdgeArray edgeLoop)
        {
            try
            {
                double minX = double.MaxValue, maxX = double.MinValue;
                double minY = double.MaxValue, maxY = double.MinValue;
                double perimeter = 0;

                foreach (Edge edge in edgeLoop)
                {
                    var curve = edge.AsCurve();
                    var start = curve.GetEndPoint(0);
                    var end = curve.GetEndPoint(1);

                    minX = Math.Min(minX, Math.Min(start.X, end.X));
                    maxX = Math.Max(maxX, Math.Max(start.X, end.X));
                    minY = Math.Min(minY, Math.Min(start.Y, end.Y));
                    maxY = Math.Max(maxY, Math.Max(start.Y, end.Y));

                    perimeter += curve.Length;
                }

                // Approximate area from bounding box (actual area would need polygon calculation)
                double widthFt = maxX - minX;
                double heightFt = maxY - minY;
                double areaSqFt = widthFt * heightFt;

                return new LoopInfo
                {
                    MinX = minX,
                    MaxX = maxX,
                    MinY = minY,
                    MaxY = maxY,
                    AreaSqM = areaSqFt * 0.092903,
                    PerimeterM = perimeter * 0.3048
                };
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Checks if loopA is fully inside loopB (indicating loopA is a hole/opening)
        /// </summary>
        private bool IsLoopFullyInside(LoopInfo loopA, LoopInfo loopB)
        {
            // Add small tolerance for edge cases
            const double tolerance = 0.01; // feet

            return loopA.MinX > loopB.MinX + tolerance &&
                   loopA.MaxX < loopB.MaxX - tolerance &&
                   loopA.MinY > loopB.MinY + tolerance &&
                   loopA.MaxY < loopB.MaxY - tolerance;
        }
    }
}
