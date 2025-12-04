using System;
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
