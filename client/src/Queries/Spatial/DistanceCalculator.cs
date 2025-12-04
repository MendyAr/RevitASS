using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;

namespace Structor.Queries.Spatial
{
    /// <summary>
    /// Provides methods for measuring distances between elements
    /// </summary>
    public class DistanceCalculator
    {
        private readonly Document _doc;

        public DistanceCalculator(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Measures distance between elements (center to center, horizontal/axial distance)
        /// Can measure between specific IDs or analyze all elements in a category
        /// </summary>
        public string MeasureDistanceBetweenElements(string elementId1 = null, string elementId2 = null,
            string categoryName = null, string levelName = null, string analysisType = "statistics", int maxResults = 10)
        {
            try
            {
                var result = new StringBuilder();

                // Case 1: Two specific element IDs provided
                if (!string.IsNullOrEmpty(elementId1) && !string.IsNullOrEmpty(elementId2))
                {
                    return MeasureDistanceBetweenTwoElements(elementId1, elementId2);
                }

                // Case 2: Category analysis
                if (string.IsNullOrEmpty(categoryName))
                {
                    return "Error: Either provide two element IDs or a category name to analyze distances.";
                }

                // Determine category
                BuiltInCategory builtInCategory;
                string displayCategoryName;

                switch (categoryName.ToLower())
                {
                    case "columns":
                    case "structural columns":
                    case "עמודים":
                        builtInCategory = BuiltInCategory.OST_StructuralColumns;
                        displayCategoryName = "Columns (עמודים)";
                        break;
                    case "walls":
                    case "קירות":
                        builtInCategory = BuiltInCategory.OST_Walls;
                        displayCategoryName = "Walls (קירות)";
                        break;
                    case "beams":
                    case "structural framing":
                    case "קורות":
                        builtInCategory = BuiltInCategory.OST_StructuralFraming;
                        displayCategoryName = "Beams (קורות)";
                        break;
                    default:
                        return $"Error: Unsupported category '{categoryName}'. Use: Columns, Walls, or Beams";
                }

                string levelInfo = !string.IsNullOrEmpty(levelName) ? $" on level '{levelName}'" : "";
                result.AppendLine($"=== DISTANCE ANALYSIS: {displayCategoryName}{levelInfo} ===");
                result.AppendLine();

                // Collect elements
                FilteredElementCollector collector = new FilteredElementCollector(_doc)
                    .OfCategory(builtInCategory)
                    .WhereElementIsNotElementType();

                if (!string.IsNullOrEmpty(levelName))
                {
                    var level = FindLevelByName(levelName);
                    if (level != null)
                    {
                        collector = collector.WherePasses(new ElementLevelFilter(level.Id));
                    }
                }

                var elements = collector.ToList();

                if (elements.Count < 2)
                {
                    return $"Need at least 2 elements to measure distance. Found {elements.Count} {displayCategoryName}.";
                }

                result.AppendLine($"Analyzing {elements.Count} elements...");
                result.AppendLine();

                // Get center points for all elements
                var elementCenters = new List<(Element elem, XYZ center)>();
                foreach (var elem in elements)
                {
                    var center = GetElementCenterPoint(elem);
                    if (center != null)
                    {
                        elementCenters.Add((elem, center));
                    }
                }

                if (elementCenters.Count < 2)
                {
                    return "Error: Could not determine center points for enough elements.";
                }

                // Calculate all pairwise distances
                var distances = new List<(Element elem1, Element elem2, double distanceHorizontal, double distance3D)>();

                for (int i = 0; i < elementCenters.Count; i++)
                {
                    for (int j = i + 1; j < elementCenters.Count; j++)
                    {
                        var p1 = elementCenters[i].center;
                        var p2 = elementCenters[j].center;

                        // Horizontal distance (XY plane only - axial distance)
                        double horizontalDist = Math.Sqrt(Math.Pow(p2.X - p1.X, 2) + Math.Pow(p2.Y - p1.Y, 2));

                        // 3D distance
                        double dist3D = p1.DistanceTo(p2);

                        distances.Add((elementCenters[i].elem, elementCenters[j].elem, horizontalDist, dist3D));
                    }
                }

                // Sort and analyze based on analysis type
                switch (analysisType?.ToLower())
                {
                    case "nearest":
                        distances = distances.OrderBy(d => d.distanceHorizontal).ToList();
                        result.AppendLine($"▶ NEAREST PAIRS (smallest horizontal distance):");
                        result.AppendLine();
                        foreach (var d in distances.Take(maxResults))
                        {
                            double distM = d.distanceHorizontal * 0.3048;
                            result.AppendLine($"  • {GetElementTypeName(d.elem1)} (ID: {d.elem1.Id.Value})");
                            result.AppendLine($"    ↔ {GetElementTypeName(d.elem2)} (ID: {d.elem2.Id.Value})");
                            result.AppendLine($"    Horizontal Distance: {distM:F3} m ({d.distanceHorizontal:F2} ft)");
                            result.AppendLine();
                        }
                        break;

                    case "farthest":
                        distances = distances.OrderByDescending(d => d.distanceHorizontal).ToList();
                        result.AppendLine($"▶ FARTHEST PAIRS (largest horizontal distance):");
                        result.AppendLine();
                        foreach (var d in distances.Take(maxResults))
                        {
                            double distM = d.distanceHorizontal * 0.3048;
                            result.AppendLine($"  • {GetElementTypeName(d.elem1)} (ID: {d.elem1.Id.Value})");
                            result.AppendLine($"    ↔ {GetElementTypeName(d.elem2)} (ID: {d.elem2.Id.Value})");
                            result.AppendLine($"    Horizontal Distance: {distM:F3} m ({d.distanceHorizontal:F2} ft)");
                            result.AppendLine();
                        }
                        break;

                    case "all":
                        distances = distances.OrderBy(d => d.distanceHorizontal).ToList();
                        result.AppendLine($"▶ ALL DISTANCES (sorted by horizontal distance):");
                        result.AppendLine();
                        foreach (var d in distances.Take(maxResults))
                        {
                            double distM = d.distanceHorizontal * 0.3048;
                            result.AppendLine($"  ID {d.elem1.Id.Value} ↔ ID {d.elem2.Id.Value}: {distM:F3} m");
                        }
                        if (distances.Count > maxResults)
                        {
                            result.AppendLine($"  ... and {distances.Count - maxResults} more pairs");
                        }
                        result.AppendLine();
                        break;

                    case "statistics":
                    default:
                        // Calculate statistics
                        double minDist = distances.Min(d => d.distanceHorizontal) * 0.3048;
                        double maxDist = distances.Max(d => d.distanceHorizontal) * 0.3048;
                        double avgDist = distances.Average(d => d.distanceHorizontal) * 0.3048;

                        var nearestPair = distances.OrderBy(d => d.distanceHorizontal).First();
                        var farthestPair = distances.OrderByDescending(d => d.distanceHorizontal).First();

                        result.AppendLine($"▶ DISTANCE STATISTICS:");
                        result.AppendLine();
                        result.AppendLine($"  Total pairs analyzed: {distances.Count}");
                        result.AppendLine();
                        result.AppendLine($"  Minimum Distance: {minDist:F3} m ({minDist * 100:F1} cm)");
                        result.AppendLine($"     Between: ID {nearestPair.elem1.Id.Value} ↔ ID {nearestPair.elem2.Id.Value}");
                        result.AppendLine();
                        result.AppendLine($"  Maximum Distance: {maxDist:F3} m ({maxDist * 100:F1} cm)");
                        result.AppendLine($"     Between: ID {farthestPair.elem1.Id.Value} ↔ ID {farthestPair.elem2.Id.Value}");
                        result.AppendLine();
                        result.AppendLine($"  Average Distance: {avgDist:F3} m ({avgDist * 100:F1} cm)");
                        result.AppendLine();

                        // Show a few examples
                        result.AppendLine($"▶ SAMPLE DISTANCES:");
                        result.AppendLine();
                        foreach (var d in distances.OrderBy(d => d.distanceHorizontal).Take(5))
                        {
                            double distM = d.distanceHorizontal * 0.3048;
                            result.AppendLine($"  ID {d.elem1.Id.Value} ↔ ID {d.elem2.Id.Value}: {distM:F3} m");
                        }
                        break;
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error measuring distances: {ex.Message}";
            }
        }

        /// <summary>
        /// Measures distance between two specific elements by ID
        /// </summary>
        private string MeasureDistanceBetweenTwoElements(string elementId1, string elementId2)
        {
            try
            {
                if (!long.TryParse(elementId1, out long id1) || !long.TryParse(elementId2, out long id2))
                {
                    return "Error: Invalid element ID format. Please provide numeric IDs.";
                }

                var elem1 = _doc.GetElement(new ElementId(id1));
                var elem2 = _doc.GetElement(new ElementId(id2));

                if (elem1 == null)
                    return $"Error: Element with ID {elementId1} not found.";
                if (elem2 == null)
                    return $"Error: Element with ID {elementId2} not found.";

                var center1 = GetElementCenterPoint(elem1);
                var center2 = GetElementCenterPoint(elem2);

                if (center1 == null || center2 == null)
                {
                    return "Error: Could not determine center points for one or both elements.";
                }

                // Calculate distances
                double horizontalDist = Math.Sqrt(Math.Pow(center2.X - center1.X, 2) + Math.Pow(center2.Y - center1.Y, 2));
                double verticalDist = Math.Abs(center2.Z - center1.Z);
                double dist3D = center1.DistanceTo(center2);

                // Convert to meters
                double horizontalM = horizontalDist * 0.3048;
                double verticalM = verticalDist * 0.3048;
                double dist3DM = dist3D * 0.3048;

                var result = new StringBuilder();
                result.AppendLine($"=== DISTANCE MEASUREMENT ===");
                result.AppendLine();
                result.AppendLine($"Element 1: {GetElementTypeName(elem1)}");
                result.AppendLine($"  ID: {elem1.Id.Value}");
                result.AppendLine($"  Category: {elem1.Category?.Name ?? "N/A"}");
                result.AppendLine($"  Center: ({center1.X * 0.3048:F3}m, {center1.Y * 0.3048:F3}m, {center1.Z * 0.3048:F3}m)");
                result.AppendLine();
                result.AppendLine($"Element 2: {GetElementTypeName(elem2)}");
                result.AppendLine($"  ID: {elem2.Id.Value}");
                result.AppendLine($"  Category: {elem2.Category?.Name ?? "N/A"}");
                result.AppendLine($"  Center: ({center2.X * 0.3048:F3}m, {center2.Y * 0.3048:F3}m, {center2.Z * 0.3048:F3}m)");
                result.AppendLine();
                result.AppendLine($"=== DISTANCES ===");
                result.AppendLine();
                result.AppendLine($"Horizontal Distance (XY): {horizontalM:F3} m ({horizontalM * 100:F1} cm)");
                result.AppendLine($"Vertical Distance (Z): {verticalM:F3} m ({verticalM * 100:F1} cm)");
                result.AppendLine($"3D Distance: {dist3DM:F3} m ({dist3DM * 100:F1} cm)");

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error measuring distance: {ex.Message}";
            }
        }

        /// <summary>
        /// Gets the center point of an element (for distance calculations)
        /// </summary>
        public XYZ GetElementCenterPoint(Element element)
        {
            try
            {
                // Method 1: LocationPoint (for columns, point-based elements)
                if (element.Location is LocationPoint lp)
                {
                    return lp.Point;
                }

                // Method 2: LocationCurve midpoint (for walls, beams)
                if (element.Location is LocationCurve lc)
                {
                    var curve = lc.Curve;
                    return (curve.GetEndPoint(0) + curve.GetEndPoint(1)) / 2;
                }

                // Method 3: Bounding box center
                var bb = element.get_BoundingBox(null);
                if (bb != null)
                {
                    return (bb.Min + bb.Max) / 2;
                }

                return null;
            }
            catch
            {
                return null;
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
