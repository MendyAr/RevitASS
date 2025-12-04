using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;

namespace Structor.Queries.Floors
{
    /// <summary>
    /// Provides methods for detecting and analyzing sloped floors (מפלס בשיפוע).
    /// A floor is considered sloped if:
    /// - It has a slope defined via Revit's slope arrow
    /// - The floor boundary points are at different Z elevations
    /// - The floor has variable vertex elevations (SlabShapeEditor)
    /// - The floor's top face is not horizontal
    /// </summary>
    public class SlopedFloorAnalyzer
    {
        private readonly Document _doc;

        // Tolerance for considering Z values as equal (in feet - Revit internal units)
        // 0.001 feet = ~0.3mm - reasonable for construction tolerance
        private const double Z_TOLERANCE_FT = 0.001;

        // Tolerance for face normal comparison (radians)
        // cos(1 degree) ~ 0.9998, so anything less than ~0.9995 is considered sloped
        private const double NORMAL_TOLERANCE = 0.0005;

        public SlopedFloorAnalyzer(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Analyzes all floors in the project or on a specific level to detect sloped floors.
        /// </summary>
        /// <param name="levelName">Optional level name to filter floors</param>
        /// <param name="includeDetails">Whether to include detailed slope information</param>
        /// <param name="maxResults">Maximum number of results to return</param>
        /// <returns>Analysis results as formatted string</returns>
        public string AnalyzeSlopedFloors(string levelName = null, bool includeDetails = true, int maxResults = 100)
        {
            try
            {
                var result = new StringBuilder();
                result.AppendLine("=== SLOPED FLOOR ANALYSIS (ניתוח רצפות משופעות) ===");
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

                // Analyze each floor
                var slopedFloors = new List<SlopedFloorInfo>();
                var flatFloors = new List<Floor>();

                foreach (var floor in floors)
                {
                    var slopeInfo = AnalyzeFloorSlope(floor);
                    if (slopeInfo.IsSloped)
                    {
                        slopedFloors.Add(slopeInfo);
                    }
                    else
                    {
                        flatFloors.Add(floor);
                    }
                }

                // Summary statistics
                result.AppendLine("=== SUMMARY ===");
                result.AppendLine($"Total floors analyzed: {floors.Count}");
                result.AppendLine($"Flat floors (שטוחות): {flatFloors.Count}");
                result.AppendLine($"Sloped floors (משופעות): {slopedFloors.Count}");
                result.AppendLine();

                if (slopedFloors.Count > 0)
                {
                    // Group by detection method for statistics
                    var byShapeEdit = slopedFloors.Count(f => f.DetectionMethod.Contains("ShapeEdit"));
                    var byGeometry = slopedFloors.Count(f => f.DetectionMethod.Contains("Geometry"));
                    var byBoundary = slopedFloors.Count(f => f.DetectionMethod.Contains("Boundary"));

                    result.AppendLine("Detection breakdown:");
                    if (byShapeEdit > 0) result.AppendLine($"  - Via Shape Editing: {byShapeEdit}");
                    if (byGeometry > 0) result.AppendLine($"  - Via Geometry Analysis: {byGeometry}");
                    if (byBoundary > 0) result.AppendLine($"  - Via Boundary Curves: {byBoundary}");
                    result.AppendLine();

                    result.AppendLine("=== SLOPED FLOORS (רצפות משופעות) ===");
                    result.AppendLine();

                    int displayCount = 0;
                    foreach (var slopeInfo in slopedFloors.OrderByDescending(f => f.SlopePercentage).Take(maxResults))
                    {
                        displayCount++;
                        result.AppendLine($"[{displayCount}] Floor ID: {slopeInfo.FloorId}");
                        result.AppendLine($"    Type: {slopeInfo.FloorTypeName}");
                        result.AppendLine($"    Level: {slopeInfo.LevelName}");

                        if (includeDetails)
                        {
                            // Slope magnitude
                            if (slopeInfo.SlopePercentage > 0)
                            {
                                result.AppendLine($"    Slope: {slopeInfo.SlopePercentage:F2}% ({slopeInfo.SlopeAngleDegrees:F2} degrees)");
                            }

                            // Elevation range
                            if (slopeInfo.MinElevation < slopeInfo.MaxElevation)
                            {
                                double minM = slopeInfo.MinElevation * 0.3048;
                                double maxM = slopeInfo.MaxElevation * 0.3048;
                                double diffMm = (slopeInfo.MaxElevation - slopeInfo.MinElevation) * 304.8;
                                result.AppendLine($"    Elevation Range: {minM:F3}m to {maxM:F3}m (diff: {diffMm:F1}mm)");
                            }

                            // Direction if available
                            if (!string.IsNullOrEmpty(slopeInfo.SlopeDirection))
                            {
                                result.AppendLine($"    Slope Direction: {slopeInfo.SlopeDirection}");
                            }

                            // Detection method
                            result.AppendLine($"    Detection: {slopeInfo.DetectionMethod}");

                            // Area if available
                            if (slopeInfo.AreaSqM > 0)
                            {
                                result.AppendLine($"    Area: {slopeInfo.AreaSqM:F2} m²");
                            }
                        }
                        result.AppendLine();
                    }

                    if (slopedFloors.Count > maxResults)
                    {
                        result.AppendLine($"... and {slopedFloors.Count - maxResults} more sloped floors");
                    }
                }
                else
                {
                    result.AppendLine("No sloped floors found. All floors are at uniform levels.");
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error analyzing sloped floors: {ex.Message}";
            }
        }

        /// <summary>
        /// Analyzes a single floor to determine if it is sloped and extract slope information.
        /// Uses multiple detection methods for comprehensive analysis.
        /// </summary>
        private SlopedFloorInfo AnalyzeFloorSlope(Floor floor)
        {
            var info = new SlopedFloorInfo
            {
                FloorId = floor.Id.Value,
                FloorTypeName = GetFloorTypeName(floor),
                LevelName = GetFloorLevelName(floor),
                AreaSqM = GetFloorArea(floor)
            };

            var detectionMethods = new List<string>();
            double maxZ = double.MinValue;
            double minZ = double.MaxValue;

            // Method 1: Check SlabShapeEditor vertices
            bool slopedByShapeEdit = CheckSlabShapeVertices(floor, ref minZ, ref maxZ);
            if (slopedByShapeEdit)
            {
                detectionMethods.Add("ShapeEdit vertices");
            }

            // Method 2: Analyze geometry for non-horizontal top face
            var geometryResult = AnalyzeFloorGeometry(floor);
            if (geometryResult.IsSloped)
            {
                if (!slopedByShapeEdit)
                {
                    minZ = Math.Min(minZ, geometryResult.MinZ);
                    maxZ = Math.Max(maxZ, geometryResult.MaxZ);
                }
                detectionMethods.Add("Geometry analysis");
                info.SlopeDirection = geometryResult.SlopeDirection;
            }

            // Method 3: Check boundary curves for varying Z
            bool slopedByBoundary = CheckBoundaryCurves(floor, ref minZ, ref maxZ);
            if (slopedByBoundary && !slopedByShapeEdit)
            {
                detectionMethods.Add("Boundary curves");
            }

            // Method 4: Check SpanDirection parameter (indicates slope arrow was used)
            bool hasSpanDirection = CheckSpanDirection(floor);
            if (hasSpanDirection && detectionMethods.Count == 0)
            {
                detectionMethods.Add("SpanDirection parameter");
            }

            // Determine if floor is sloped
            info.IsSloped = detectionMethods.Count > 0;

            if (info.IsSloped)
            {
                info.DetectionMethod = string.Join(", ", detectionMethods);

                // Calculate slope metrics if we have valid elevation data
                if (minZ < double.MaxValue && maxZ > double.MinValue && maxZ > minZ)
                {
                    info.MinElevation = minZ;
                    info.MaxElevation = maxZ;

                    // Estimate horizontal run from floor area (approximate as square)
                    double areaSqFt = info.AreaSqM / 0.092903;
                    double approximateRun = Math.Sqrt(areaSqFt); // Rough diagonal

                    if (approximateRun > 0)
                    {
                        double rise = maxZ - minZ;
                        double slopeRatio = rise / approximateRun;
                        info.SlopePercentage = Math.Abs(slopeRatio * 100);
                        info.SlopeAngleDegrees = Math.Abs(Math.Atan(slopeRatio) * 180 / Math.PI);
                    }
                }
                else if (geometryResult.SlopeAngle > 0)
                {
                    // Use geometry-derived slope if available
                    info.SlopeAngleDegrees = geometryResult.SlopeAngle * 180 / Math.PI;
                    info.SlopePercentage = Math.Tan(geometryResult.SlopeAngle) * 100;
                }
            }

            return info;
        }

        /// <summary>
        /// Checks SlabShapeEditor vertices for varying Z elevations.
        /// Returns true if vertices have different Z values indicating a shaped/sloped slab.
        /// </summary>
        private bool CheckSlabShapeVertices(Floor floor, ref double minZ, ref double maxZ)
        {
            try
            {
                var shapeEditor = floor.GetSlabShapeEditor();
                if (shapeEditor == null || !shapeEditor.IsEnabled)
                {
                    return false;
                }

                var vertices = shapeEditor.SlabShapeVertices;
                if (vertices == null || vertices.Size == 0)
                {
                    return false;
                }

                var zValues = new List<double>();
                foreach (SlabShapeVertex vertex in vertices)
                {
                    if (vertex != null)
                    {
                        XYZ position = vertex.Position;
                        zValues.Add(position.Z);
                        minZ = Math.Min(minZ, position.Z);
                        maxZ = Math.Max(maxZ, position.Z);
                    }
                }

                if (zValues.Count < 2)
                {
                    return false;
                }

                // Check if Z values vary beyond tolerance
                double zMin = zValues.Min();
                double zMax = zValues.Max();
                return (zMax - zMin) > Z_TOLERANCE_FT;
            }
            catch
            {
                // SlabShapeEditor may throw for certain floor types
                return false;
            }
        }

        /// <summary>
        /// Analyzes floor geometry to detect non-horizontal top faces.
        /// </summary>
        private GeometryAnalysisResult AnalyzeFloorGeometry(Floor floor)
        {
            var result = new GeometryAnalysisResult();

            try
            {
                var geomOptions = new Options
                {
                    ComputeReferences = false,
                    DetailLevel = ViewDetailLevel.Medium
                };

                var geomElem = floor.get_Geometry(geomOptions);
                if (geomElem == null)
                {
                    return result;
                }

                foreach (var geomObj in geomElem)
                {
                    Solid solid = geomObj as Solid;
                    if (solid == null || solid.Volume < 0.001)
                    {
                        continue;
                    }

                    foreach (Face face in solid.Faces)
                    {
                        // Look for top faces (normal pointing generally upward)
                        if (face is PlanarFace planarFace)
                        {
                            XYZ normal = planarFace.FaceNormal;

                            // Check if this is a top face (Z component > 0.5)
                            if (normal.Z > 0.5)
                            {
                                // Check if normal is not perfectly vertical (would be Z = 1.0)
                                // A sloped face will have Z < 1.0
                                if (Math.Abs(normal.Z - 1.0) > NORMAL_TOLERANCE)
                                {
                                    result.IsSloped = true;

                                    // Calculate slope angle from normal
                                    result.SlopeAngle = Math.Acos(Math.Min(1.0, Math.Abs(normal.Z)));

                                    // Determine slope direction
                                    double horizontalLength = Math.Sqrt(normal.X * normal.X + normal.Y * normal.Y);
                                    if (horizontalLength > 0.001)
                                    {
                                        double angleDegrees = Math.Atan2(normal.Y, normal.X) * 180 / Math.PI;
                                        result.SlopeDirection = GetDirectionString(angleDegrees);
                                    }
                                }

                                // Get Z range from face vertices
                                var mesh = face.Triangulate();
                                if (mesh != null)
                                {
                                    foreach (XYZ point in mesh.Vertices)
                                    {
                                        result.MinZ = Math.Min(result.MinZ, point.Z);
                                        result.MaxZ = Math.Max(result.MaxZ, point.Z);
                                    }
                                }
                            }
                        }
                        else if (face is RuledFace || face is CylindricalFace || face is ConicalFace)
                        {
                            // Non-planar top face = definitely sloped/curved
                            // Get bounding box to estimate Z range
                            var bbox = face.GetBoundingBox();
                            if (bbox != null)
                            {
                                UV min = bbox.Min;
                                UV max = bbox.Max;

                                // Sample points to get Z range
                                for (int i = 0; i <= 4; i++)
                                {
                                    for (int j = 0; j <= 4; j++)
                                    {
                                        double u = min.U + (max.U - min.U) * i / 4.0;
                                        double v = min.V + (max.V - min.V) * j / 4.0;
                                        try
                                        {
                                            XYZ point = face.Evaluate(new UV(u, v));
                                            if (point.Z > 0) // Top face check
                                            {
                                                result.MinZ = Math.Min(result.MinZ, point.Z);
                                                result.MaxZ = Math.Max(result.MaxZ, point.Z);
                                            }
                                        }
                                        catch { }
                                    }
                                }

                                if (result.MaxZ - result.MinZ > Z_TOLERANCE_FT)
                                {
                                    result.IsSloped = true;
                                    result.SlopeDirection = "Variable (non-planar surface)";
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
                // Geometry access may fail for certain elements
            }

            return result;
        }

        /// <summary>
        /// Checks floor sketch boundary curves for varying Z elevations.
        /// </summary>
        private bool CheckBoundaryCurves(Floor floor, ref double minZ, ref double maxZ)
        {
            try
            {
                // Get the floor sketch
                var sketch = _doc.GetElement(floor.SketchId) as Sketch;
                if (sketch == null)
                {
                    return false;
                }

                var profile = sketch.Profile;
                if (profile == null || profile.Size == 0)
                {
                    return false;
                }

                var zValues = new List<double>();

                foreach (CurveArray curveArray in profile)
                {
                    foreach (Curve curve in curveArray)
                    {
                        // Check endpoints
                        XYZ start = curve.GetEndPoint(0);
                        XYZ end = curve.GetEndPoint(1);

                        zValues.Add(start.Z);
                        zValues.Add(end.Z);
                        minZ = Math.Min(minZ, Math.Min(start.Z, end.Z));
                        maxZ = Math.Max(maxZ, Math.Max(start.Z, end.Z));

                        // For non-linear curves, sample midpoints
                        if (!(curve is Line))
                        {
                            XYZ mid = curve.Evaluate(0.5, true);
                            zValues.Add(mid.Z);
                            minZ = Math.Min(minZ, mid.Z);
                            maxZ = Math.Max(maxZ, mid.Z);
                        }
                    }
                }

                if (zValues.Count < 2)
                {
                    return false;
                }

                double zMin = zValues.Min();
                double zMax = zValues.Max();
                return (zMax - zMin) > Z_TOLERANCE_FT;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Checks if floor has SpanDirection parameter set (indicates slope arrow usage).
        /// </summary>
        private bool CheckSpanDirection(Floor floor)
        {
            try
            {
                // Check for span direction parameter which indicates slope arrow
                var spanParam = floor.get_Parameter(BuiltInParameter.FLOOR_PARAM_SPAN_DIRECTION);
                if (spanParam != null && spanParam.HasValue)
                {
                    // If span direction is set to a specific angle, floor has slope
                    double spanDirection = spanParam.AsDouble();
                    // SpanDirection of 0 doesn't necessarily mean no slope
                    // We need other indicators, but non-zero is a hint
                    return Math.Abs(spanDirection) > 0.001;
                }

                // Also check structural slope parameter
                var slopeParam = floor.LookupParameter("Slope");
                if (slopeParam != null && slopeParam.HasValue)
                {
                    double slope = slopeParam.AsDouble();
                    return Math.Abs(slope) > 0.001;
                }

                return false;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Converts an angle to a compass direction string.
        /// </summary>
        private string GetDirectionString(double angleDegrees)
        {
            // Normalize to 0-360
            while (angleDegrees < 0) angleDegrees += 360;
            while (angleDegrees >= 360) angleDegrees -= 360;

            if (angleDegrees >= 337.5 || angleDegrees < 22.5) return "East (+X)";
            if (angleDegrees >= 22.5 && angleDegrees < 67.5) return "Northeast";
            if (angleDegrees >= 67.5 && angleDegrees < 112.5) return "North (+Y)";
            if (angleDegrees >= 112.5 && angleDegrees < 157.5) return "Northwest";
            if (angleDegrees >= 157.5 && angleDegrees < 202.5) return "West (-X)";
            if (angleDegrees >= 202.5 && angleDegrees < 247.5) return "Southwest";
            if (angleDegrees >= 247.5 && angleDegrees < 292.5) return "South (-Y)";
            if (angleDegrees >= 292.5 && angleDegrees < 337.5) return "Southeast";

            return $"{angleDegrees:F1} degrees";
        }

        /// <summary>
        /// Gets the type name of a floor.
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
        /// Gets the level name for a floor.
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
        /// Gets the area of a floor in square meters.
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

        #region Helper Classes

        /// <summary>
        /// Contains information about a sloped floor.
        /// </summary>
        private class SlopedFloorInfo
        {
            public long FloorId { get; set; }
            public string FloorTypeName { get; set; }
            public string LevelName { get; set; }
            public bool IsSloped { get; set; }
            public double SlopePercentage { get; set; }
            public double SlopeAngleDegrees { get; set; }
            public double MinElevation { get; set; } = double.MaxValue;
            public double MaxElevation { get; set; } = double.MinValue;
            public string SlopeDirection { get; set; }
            public string DetectionMethod { get; set; }
            public double AreaSqM { get; set; }
        }

        /// <summary>
        /// Result of geometry analysis for slope detection.
        /// </summary>
        private class GeometryAnalysisResult
        {
            public bool IsSloped { get; set; }
            public double SlopeAngle { get; set; }
            public string SlopeDirection { get; set; }
            public double MinZ { get; set; } = double.MaxValue;
            public double MaxZ { get; set; } = double.MinValue;
        }

        #endregion
    }
}
