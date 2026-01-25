using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;

namespace Structor.Queries.Beams
{
    /// <summary>
    /// Provides methods for detecting and analyzing sloped beams (קורות משופעות).
    /// A beam is considered sloped if its start and end points have different Z elevations.
    /// </summary>
    public class SlopedBeamAnalyzer
    {
        private readonly Document _doc;

        // Default minimum slope angle in degrees to consider as sloped
        private const double DEFAULT_MIN_SLOPE_DEGREES = 1.0;

        public SlopedBeamAnalyzer(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Finds and analyzes all sloped beams in the project or on a specific level.
        /// </summary>
        /// <param name="levelName">Optional level name to filter beams</param>
        /// <param name="minSlopeAngle">Minimum slope angle in degrees to consider as sloped (default 1.0)</param>
        /// <param name="includeDetails">Whether to include detailed slope information</param>
        /// <param name="maxResults">Maximum number of results to return</param>
        /// <returns>Analysis results as formatted string</returns>
        public string FindSlopedBeams(string levelName = null, double minSlopeAngle = DEFAULT_MIN_SLOPE_DEGREES,
                                       bool includeDetails = true, int maxResults = 100)
        {
            try
            {
                var result = new StringBuilder();
                result.AppendLine("=== SLOPED BEAM ANALYSIS (ניתוח קורות משופעות) ===");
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

                result.AppendLine($"Minimum slope angle threshold: {minSlopeAngle:F1} degrees");
                result.AppendLine();

                // Collect all structural framing (beams)
                var beamsCollector = new FilteredElementCollector(_doc)
                    .OfClass(typeof(FamilyInstance))
                    .OfCategory(BuiltInCategory.OST_StructuralFraming)
                    .WhereElementIsNotElementType();

                if (filterLevel != null)
                {
                    beamsCollector = beamsCollector.WherePasses(new ElementLevelFilter(filterLevel.Id));
                }

                var beams = beamsCollector.Cast<FamilyInstance>().ToList();

                if (beams.Count == 0)
                {
                    return filterLevel != null
                        ? $"No beams found on level '{levelName}'."
                        : "No beams found in the project.";
                }

                result.AppendLine($"Analyzing {beams.Count} beam(s)...");
                result.AppendLine();

                // Analyze each beam
                var slopedBeams = new List<SlopedBeamInfo>();
                var horizontalBeams = new List<FamilyInstance>();

                foreach (var beam in beams)
                {
                    var beamInfo = AnalyzeBeamSlope(beam, minSlopeAngle);
                    if (beamInfo.IsSloped)
                    {
                        slopedBeams.Add(beamInfo);
                    }
                    else
                    {
                        horizontalBeams.Add(beam);
                    }
                }

                // Summary statistics
                result.AppendLine("=== SUMMARY ===");
                result.AppendLine($"Total beams analyzed: {beams.Count}");
                result.AppendLine($"Horizontal beams (אופקיות): {horizontalBeams.Count}");
                result.AppendLine($"Sloped beams (משופעות): {slopedBeams.Count}");
                result.AppendLine();

                if (slopedBeams.Count > 0)
                {
                    // Statistics on slope angles
                    double avgAngle = slopedBeams.Average(b => b.SlopeAngleDegrees);
                    double maxAngle = slopedBeams.Max(b => b.SlopeAngleDegrees);
                    double minAngle = slopedBeams.Min(b => b.SlopeAngleDegrees);

                    result.AppendLine("Slope angle statistics:");
                    result.AppendLine($"  - Minimum: {minAngle:F2} degrees");
                    result.AppendLine($"  - Maximum: {maxAngle:F2} degrees");
                    result.AppendLine($"  - Average: {avgAngle:F2} degrees");
                    result.AppendLine();

                    result.AppendLine("=== SLOPED BEAMS (קורות משופעות) ===");
                    result.AppendLine();

                    int displayCount = 0;
                    foreach (var beamInfo in slopedBeams.OrderByDescending(b => b.SlopeAngleDegrees).Take(maxResults))
                    {
                        displayCount++;
                        result.AppendLine($"[{displayCount}] Beam ID: {beamInfo.BeamId}");
                        result.AppendLine($"    Type: {beamInfo.BeamTypeName}");
                        result.AppendLine($"    Level: {beamInfo.LevelName}");

                        if (includeDetails)
                        {
                            // Slope magnitude
                            result.AppendLine($"    Slope: {beamInfo.SlopeAngleDegrees:F2} degrees ({beamInfo.SlopePercentage:F2}%)");

                            // Elevation range
                            double startM = beamInfo.StartElevation * 0.3048;
                            double endM = beamInfo.EndElevation * 0.3048;
                            double diffMm = Math.Abs(beamInfo.EndElevation - beamInfo.StartElevation) * 304.8;
                            result.AppendLine($"    Start elevation: {startM:F3}m");
                            result.AppendLine($"    End elevation: {endM:F3}m");
                            result.AppendLine($"    Elevation difference: {diffMm:F1}mm");

                            // Direction
                            result.AppendLine($"    Slope direction: {beamInfo.SlopeDirection}");

                            // Length
                            if (beamInfo.LengthM > 0)
                            {
                                result.AppendLine($"    Length: {beamInfo.LengthM:F2}m");
                            }
                        }
                        result.AppendLine();
                    }

                    if (slopedBeams.Count > maxResults)
                    {
                        result.AppendLine($"... and {slopedBeams.Count - maxResults} more sloped beams");
                    }
                }
                else
                {
                    result.AppendLine($"No sloped beams found (above {minSlopeAngle:F1} degree threshold). All beams are horizontal.");
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error analyzing sloped beams: {ex.Message}";
            }
        }

        /// <summary>
        /// Analyzes a single beam to determine if it is sloped and extract slope information.
        /// </summary>
        private SlopedBeamInfo AnalyzeBeamSlope(FamilyInstance beam, double minSlopeAngle)
        {
            var info = new SlopedBeamInfo
            {
                BeamId = beam.Id.Value,
                BeamTypeName = GetBeamTypeName(beam),
                LevelName = GetBeamLevelName(beam)
            };

            try
            {
                // Get the beam's location curve
                if (beam.Location is LocationCurve locationCurve)
                {
                    Curve curve = locationCurve.Curve;
                    XYZ startPoint = curve.GetEndPoint(0);
                    XYZ endPoint = curve.GetEndPoint(1);

                    info.StartElevation = startPoint.Z;
                    info.EndElevation = endPoint.Z;

                    // Calculate rise (vertical difference) and run (horizontal distance)
                    double rise = Math.Abs(endPoint.Z - startPoint.Z);
                    double horizontalRun = Math.Sqrt(
                        Math.Pow(endPoint.X - startPoint.X, 2) +
                        Math.Pow(endPoint.Y - startPoint.Y, 2)
                    );

                    // Calculate total length
                    info.LengthM = curve.Length * 0.3048;

                    // Avoid divide by zero
                    if (horizontalRun > 0.001)
                    {
                        double slopeAngleRadians = Math.Atan(rise / horizontalRun);
                        info.SlopeAngleDegrees = slopeAngleRadians * 180 / Math.PI;
                        info.SlopePercentage = (rise / horizontalRun) * 100;

                        // Check if slope exceeds threshold
                        info.IsSloped = info.SlopeAngleDegrees >= minSlopeAngle;

                        // Determine slope direction (which end is higher)
                        if (info.IsSloped)
                        {
                            if (endPoint.Z > startPoint.Z)
                            {
                                info.SlopeDirection = "Rising (start to end)";
                            }
                            else
                            {
                                info.SlopeDirection = "Falling (start to end)";
                            }

                            // Add compass direction
                            double azimuth = Math.Atan2(endPoint.Y - startPoint.Y, endPoint.X - startPoint.X) * 180 / Math.PI;
                            info.SlopeDirection += $" toward {GetDirectionString(azimuth)}";
                        }
                    }
                    else if (rise > 0.001)
                    {
                        // Vertical beam (horizontal run is ~0 but there's vertical rise)
                        info.IsSloped = true;
                        info.SlopeAngleDegrees = 90.0;
                        info.SlopePercentage = double.PositiveInfinity;
                        info.SlopeDirection = "Vertical";
                    }
                }
            }
            catch
            {
                // Location access may fail for certain elements
            }

            return info;
        }

        /// <summary>
        /// Gets the type name of a beam.
        /// </summary>
        private string GetBeamTypeName(FamilyInstance beam)
        {
            try
            {
                var symbol = beam.Symbol;
                if (symbol != null)
                {
                    return $"{symbol.FamilyName}: {symbol.Name}";
                }
                return "Unknown Type";
            }
            catch
            {
                return "Unknown Type";
            }
        }

        /// <summary>
        /// Gets the level name for a beam.
        /// </summary>
        private string GetBeamLevelName(FamilyInstance beam)
        {
            try
            {
                // Try reference level parameter first
                var levelParam = beam.get_Parameter(BuiltInParameter.INSTANCE_REFERENCE_LEVEL_PARAM);
                if (levelParam != null && levelParam.HasValue)
                {
                    var level = _doc.GetElement(levelParam.AsElementId()) as Level;
                    if (level != null)
                    {
                        return level.Name;
                    }
                }

                // Fall back to Level property
                if (beam.LevelId != null && beam.LevelId != ElementId.InvalidElementId)
                {
                    var level = _doc.GetElement(beam.LevelId) as Level;
                    if (level != null)
                    {
                        return level.Name;
                    }
                }

                return "Unknown Level";
            }
            catch
            {
                return "Unknown Level";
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
        /// Contains information about a sloped beam.
        /// </summary>
        private class SlopedBeamInfo
        {
            public long BeamId { get; set; }
            public string BeamTypeName { get; set; }
            public string LevelName { get; set; }
            public bool IsSloped { get; set; }
            public double SlopePercentage { get; set; }
            public double SlopeAngleDegrees { get; set; }
            public double StartElevation { get; set; }
            public double EndElevation { get; set; }
            public string SlopeDirection { get; set; }
            public double LengthM { get; set; }
        }

        #endregion
    }
}
