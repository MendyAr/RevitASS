using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;

namespace Structor.Queries.Floors
{
    /// <summary>
    /// Provides methods for analyzing floor connectivity with walls and columns
    /// </summary>
    public class FloorConnectionAnalyzer
    {
        private readonly Document _doc;

        public FloorConnectionAnalyzer(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Analyzes floor connectivity - finds floors without walls/columns connected
        /// </summary>
        public string AnalyzeFloorConnections(string analysisType, string floorId = null, string levelName = null,
            int minConnections = 3, double toleranceCm = 15, bool includeDetails = true, int maxResults = 50)
        {
            try
            {
                var result = new StringBuilder();
                double toleranceFt = toleranceCm / 30.48;

                result.AppendLine($"=== FLOOR CONNECTIVITY ANALYSIS ===");
                result.AppendLine($"Tolerance: {toleranceCm} cm");
                if (!string.IsNullOrEmpty(levelName))
                    result.AppendLine($"Level filter: {levelName}");
                result.AppendLine();

                Level filterLevel = null;
                if (!string.IsNullOrEmpty(levelName))
                {
                    filterLevel = FindLevelByName(levelName);
                }

                // Handle floor_details for specific floor
                if (analysisType.ToLower() == "floor_details" && !string.IsNullOrEmpty(floorId))
                {
                    return AnalyzeSpecificFloorConnections(floorId, toleranceFt, includeDetails);
                }

                // Get all floors
                var floorsCollector = new FilteredElementCollector(_doc)
                    .OfCategory(BuiltInCategory.OST_Floors)
                    .WhereElementIsNotElementType();

                if (filterLevel != null)
                {
                    floorsCollector = floorsCollector.WherePasses(new ElementLevelFilter(filterLevel.Id));
                }

                var floors = floorsCollector.ToList();

                if (floors.Count == 0)
                {
                    return "No floors found in the project.";
                }

                // Get all walls and columns
                var walls = new FilteredElementCollector(_doc)
                    .OfCategory(BuiltInCategory.OST_Walls)
                    .WhereElementIsNotElementType()
                    .ToList();

                var columns = new FilteredElementCollector(_doc)
                    .OfCategory(BuiltInCategory.OST_StructuralColumns)
                    .WhereElementIsNotElementType()
                    .ToList();

                result.AppendLine($"Analyzing {floors.Count} floors against {walls.Count} walls and {columns.Count} columns...");
                result.AppendLine();

                // Analyze each floor
                var floorAnalysis = new List<(Element floor, int wallCount, int columnCount, List<Element> connectedWalls, List<Element> connectedColumns)>();

                foreach (var floor in floors)
                {
                    var floorBB = floor.get_BoundingBox(null);
                    if (floorBB == null) continue;

                    var connectedWalls = new List<Element>();
                    var connectedColumns = new List<Element>();

                    // Check walls connected to this floor
                    foreach (var wall in walls)
                    {
                        if (IsElementConnectedToFloor(wall, floorBB, toleranceFt))
                        {
                            connectedWalls.Add(wall);
                        }
                    }

                    // Check columns connected to this floor
                    foreach (var column in columns)
                    {
                        if (IsElementConnectedToFloor(column, floorBB, toleranceFt))
                        {
                            connectedColumns.Add(column);
                        }
                    }

                    floorAnalysis.Add((floor, connectedWalls.Count, connectedColumns.Count, connectedWalls, connectedColumns));
                }

                // Filter and display based on analysis type
                switch (analysisType.ToLower())
                {
                    case "orphan_floors":
                        var orphanFloors = floorAnalysis.Where(f => f.wallCount == 0 && f.columnCount == 0).ToList();
                        result.AppendLine($"▶ ORPHAN FLOORS (no walls or columns connected):");
                        result.AppendLine();

                        if (orphanFloors.Count == 0)
                        {
                            result.AppendLine("  No orphan floors found! All floors have at least one connection.");
                        }
                        else
                        {
                            result.AppendLine($"  Found {orphanFloors.Count} orphan floor(s):");
                            result.AppendLine();

                            foreach (var item in orphanFloors.Take(maxResults))
                            {
                                result.AppendLine($"    • Floor ID: {item.floor.Id.Value}");
                                result.AppendLine($"      Type: {GetElementTypeName(item.floor)}");
                                var bb = item.floor.get_BoundingBox(null);
                                if (bb != null)
                                {
                                    double areaM2 = (bb.Max.X - bb.Min.X) * (bb.Max.Y - bb.Min.Y) * 0.3048 * 0.3048;
                                    result.AppendLine($"      Approx Area: {areaM2:F2} m²");
                                }
                                result.AppendLine();
                            }
                        }
                        break;

                    case "low_support":
                        var lowSupportFloors = floorAnalysis
                            .Where(f => (f.wallCount + f.columnCount) < minConnections && (f.wallCount + f.columnCount) > 0)
                            .OrderBy(f => f.wallCount + f.columnCount)
                            .ToList();

                        result.AppendLine($"▶ FLOORS WITH LOW SUPPORT (less than {minConnections} connections):");
                        result.AppendLine();

                        if (lowSupportFloors.Count == 0)
                        {
                            result.AppendLine($"  All floors have at least {minConnections} connections.");
                        }
                        else
                        {
                            result.AppendLine($"  Found {lowSupportFloors.Count} floor(s) with low support:");
                            result.AppendLine();

                            foreach (var item in lowSupportFloors.Take(maxResults))
                            {
                                int totalConnections = item.wallCount + item.columnCount;
                                result.AppendLine($"    • Floor ID: {item.floor.Id.Value}");
                                result.AppendLine($"      Type: {GetElementTypeName(item.floor)}");
                                result.AppendLine($"      Connections: {totalConnections} ({item.wallCount} walls, {item.columnCount} columns)");
                                result.AppendLine();
                            }
                        }
                        break;

                    case "full_analysis":
                    default:
                        // Sort by total connections (ascending - show problematic first)
                        var sortedFloors = floorAnalysis.OrderBy(f => f.wallCount + f.columnCount).ToList();

                        result.AppendLine($"▶ FULL FLOOR CONNECTIVITY ANALYSIS:");
                        result.AppendLine();

                        // Statistics
                        int orphanCount = floorAnalysis.Count(f => f.wallCount == 0 && f.columnCount == 0);
                        int lowSupportCount = floorAnalysis.Count(f => (f.wallCount + f.columnCount) < minConnections);
                        double avgConnections = floorAnalysis.Average(f => f.wallCount + f.columnCount);

                        result.AppendLine($"  Statistics:");
                        result.AppendLine($"     Total floors: {floors.Count}");
                        result.AppendLine($"     Orphan floors (0 connections): {orphanCount}");
                        result.AppendLine($"     Low support floors (<{minConnections}): {lowSupportCount}");
                        result.AppendLine($"     Average connections per floor: {avgConnections:F1}");
                        result.AppendLine();

                        if (includeDetails)
                        {
                            result.AppendLine($"  Floor Details (sorted by connection count):");
                            result.AppendLine();

                            foreach (var item in sortedFloors.Take(maxResults))
                            {
                                int totalConnections = item.wallCount + item.columnCount;
                                string status = totalConnections == 0 ? "ORPHAN" :
                                                totalConnections < minConnections ? "LOW" : "OK";

                                result.AppendLine($"    {status} Floor ID: {item.floor.Id.Value}");
                                result.AppendLine($"       Walls: {item.wallCount}, Columns: {item.columnCount}");
                                result.AppendLine();
                            }
                        }
                        break;
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error analyzing floor connections: {ex.Message}";
            }
        }

        /// <summary>
        /// Analyzes connections for a specific floor by ID
        /// </summary>
        private string AnalyzeSpecificFloorConnections(string floorId, double toleranceFt, bool includeDetails)
        {
            try
            {
                if (!long.TryParse(floorId, out long id))
                {
                    return "Error: Invalid floor ID format.";
                }

                var floor = _doc.GetElement(new ElementId(id));
                if (floor == null)
                {
                    return $"Error: Floor with ID {floorId} not found.";
                }

                var floorBB = floor.get_BoundingBox(null);
                if (floorBB == null)
                {
                    return "Error: Could not get floor bounding box.";
                }

                var result = new StringBuilder();
                result.AppendLine($"=== FLOOR CONNECTION DETAILS ===");
                result.AppendLine();
                result.AppendLine($"Floor ID: {floor.Id.Value}");
                result.AppendLine($"Type: {GetElementTypeName(floor)}");

                double areaM2 = (floorBB.Max.X - floorBB.Min.X) * (floorBB.Max.Y - floorBB.Min.Y) * 0.3048 * 0.3048;
                result.AppendLine($"Approx Area: {areaM2:F2} m²");
                result.AppendLine();

                // Get all walls and columns
                var walls = new FilteredElementCollector(_doc)
                    .OfCategory(BuiltInCategory.OST_Walls)
                    .WhereElementIsNotElementType()
                    .ToList();

                var columns = new FilteredElementCollector(_doc)
                    .OfCategory(BuiltInCategory.OST_StructuralColumns)
                    .WhereElementIsNotElementType()
                    .ToList();

                var connectedWalls = new List<Element>();
                var connectedColumns = new List<Element>();

                foreach (var wall in walls)
                {
                    if (IsElementConnectedToFloor(wall, floorBB, toleranceFt))
                    {
                        connectedWalls.Add(wall);
                    }
                }

                foreach (var column in columns)
                {
                    if (IsElementConnectedToFloor(column, floorBB, toleranceFt))
                    {
                        connectedColumns.Add(column);
                    }
                }

                result.AppendLine($"▶ CONNECTED WALLS: {connectedWalls.Count}");
                if (includeDetails && connectedWalls.Count > 0)
                {
                    result.AppendLine();
                    foreach (var wall in connectedWalls.Take(20))
                    {
                        result.AppendLine($"    • Wall ID: {wall.Id.Value} - {GetElementTypeName(wall)}");
                    }
                    if (connectedWalls.Count > 20)
                    {
                        result.AppendLine($"    ... and {connectedWalls.Count - 20} more walls");
                    }
                }
                result.AppendLine();

                result.AppendLine($"▶ CONNECTED COLUMNS: {connectedColumns.Count}");
                if (includeDetails && connectedColumns.Count > 0)
                {
                    result.AppendLine();
                    foreach (var column in connectedColumns.Take(20))
                    {
                        result.AppendLine($"    • Column ID: {column.Id.Value} - {GetElementTypeName(column)}");
                    }
                    if (connectedColumns.Count > 20)
                    {
                        result.AppendLine($"    ... and {connectedColumns.Count - 20} more columns");
                    }
                }
                result.AppendLine();

                int totalConnections = connectedWalls.Count + connectedColumns.Count;
                if (totalConnections == 0)
                {
                    result.AppendLine("STATUS: ORPHAN FLOOR - No walls or columns connected!");
                }
                else if (totalConnections < 3)
                {
                    result.AppendLine($"STATUS: LOW SUPPORT - Only {totalConnections} connection(s)");
                }
                else
                {
                    result.AppendLine($"STATUS: OK - {totalConnections} connections");
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error analyzing floor: {ex.Message}";
            }
        }

        /// <summary>
        /// Checks if an element (wall/column) is connected to a floor
        /// </summary>
        private bool IsElementConnectedToFloor(Element element, BoundingBoxXYZ floorBB, double tolerance)
        {
            try
            {
                var elemBB = element.get_BoundingBox(null);
                if (elemBB == null) return false;

                // Check if element's base or top is near the floor's elevation
                double floorTop = floorBB.Max.Z;
                double floorBottom = floorBB.Min.Z;

                bool zConnected = (Math.Abs(elemBB.Min.Z - floorTop) < tolerance) ||
                                  (Math.Abs(elemBB.Max.Z - floorBottom) < tolerance) ||
                                  (Math.Abs(elemBB.Min.Z - floorBottom) < tolerance) ||
                                  (Math.Abs(elemBB.Max.Z - floorTop) < tolerance) ||
                                  (elemBB.Min.Z <= floorTop + tolerance && elemBB.Max.Z >= floorBottom - tolerance);

                if (!zConnected) return false;

                // Check XY overlap
                bool xOverlap = elemBB.Max.X >= floorBB.Min.X - tolerance && elemBB.Min.X <= floorBB.Max.X + tolerance;
                bool yOverlap = elemBB.Max.Y >= floorBB.Min.Y - tolerance && elemBB.Min.Y <= floorBB.Max.Y + tolerance;

                return xOverlap && yOverlap;
            }
            catch
            {
                return false;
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

        private Level FindLevelByName(string levelName)
        {
            return new FilteredElementCollector(_doc)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .FirstOrDefault(l => l.Name.Equals(levelName, StringComparison.OrdinalIgnoreCase));
        }
    }
}
