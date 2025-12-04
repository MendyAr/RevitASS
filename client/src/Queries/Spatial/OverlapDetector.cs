using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;

namespace Structor.Queries.Spatial
{
    /// <summary>
    /// Provides methods for detecting overlapping/duplicate elements
    /// </summary>
    public class OverlapDetector
    {
        private readonly Document _doc;

        public OverlapDetector(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Finds overlapping/duplicate elements at the same location (clash detection)
        /// </summary>
        public string FindOverlappingElements(string categoryName, string levelName = null, double toleranceMm = 10)
        {
            try
            {
                var result = new StringBuilder();
                double toleranceFeet = toleranceMm / 304.8; // Convert mm to feet
                string levelInfo = !string.IsNullOrEmpty(levelName) ? $" on level '{levelName}'" : "";

                var overlaps = new List<(Element elem1, Element elem2, string overlapType, double distance)>();

                // Determine which categories to check
                var categoriesToCheck = new List<BuiltInCategory>();
                switch (categoryName.ToLower())
                {
                    case "columns":
                    case "עמודים":
                        categoriesToCheck.Add(BuiltInCategory.OST_StructuralColumns);
                        break;
                    case "walls":
                    case "קירות":
                        categoriesToCheck.Add(BuiltInCategory.OST_Walls);
                        break;
                    case "beams":
                    case "קורות":
                        categoriesToCheck.Add(BuiltInCategory.OST_StructuralFraming);
                        break;
                    case "floors":
                    case "רצפות":
                        categoriesToCheck.Add(BuiltInCategory.OST_Floors);
                        break;
                    case "all":
                    case "הכל":
                        categoriesToCheck.Add(BuiltInCategory.OST_StructuralColumns);
                        categoriesToCheck.Add(BuiltInCategory.OST_Walls);
                        categoriesToCheck.Add(BuiltInCategory.OST_StructuralFraming);
                        categoriesToCheck.Add(BuiltInCategory.OST_Floors);
                        break;
                    default:
                        return $"Error: Unsupported category '{categoryName}'. Use: Columns, Walls, Beams, Floors, or All";
                }

                result.AppendLine($"=== OVERLAP/DUPLICATE DETECTION{levelInfo} ===");
                result.AppendLine($"Tolerance: {toleranceMm}mm");
                result.AppendLine();

                foreach (var category in categoriesToCheck)
                {
                    var categoryOverlaps = FindOverlapsInCategory(category, levelName, toleranceFeet);
                    overlaps.AddRange(categoryOverlaps);
                }

                if (overlaps.Count == 0)
                {
                    result.AppendLine("No overlapping or duplicate elements found!");
                    return result.ToString();
                }

                result.AppendLine($"Found {overlaps.Count} potential overlap(s)/duplicate(s):");
                result.AppendLine();

                // Group by category
                var groupedByCategory = overlaps.GroupBy(o => o.elem1.Category?.Name ?? "Unknown");

                foreach (var categoryGroup in groupedByCategory)
                {
                    result.AppendLine($"▶ {categoryGroup.Key}: {categoryGroup.Count()} overlap(s)");
                    result.AppendLine();

                    int count = 0;
                    foreach (var overlap in categoryGroup)
                    {
                        count++;
                        if (count > 10)
                        {
                            result.AppendLine($"  ... and {categoryGroup.Count() - 10} more");
                            break;
                        }

                        result.AppendLine($"  {count}. {overlap.overlapType}");
                        result.AppendLine($"     Element 1: ID {overlap.elem1.Id.Value} - {GetElementTypeName(overlap.elem1)}");
                        result.AppendLine($"     Element 2: ID {overlap.elem2.Id.Value} - {GetElementTypeName(overlap.elem2)}");
                        result.AppendLine($"     Distance: {overlap.distance * 304.8:F1}mm");
                        result.AppendLine();
                    }
                }

                result.AppendLine("=== SUMMARY ===");
                result.AppendLine($"Total overlaps found: {overlaps.Count}");
                result.AppendLine();
                result.AppendLine("To fix: Review element IDs above and delete duplicates or move overlapping elements.");

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error finding overlaps: {ex.Message}";
            }
        }

        private List<(Element, Element, string, double)> FindOverlapsInCategory(BuiltInCategory category, string levelName, double toleranceFeet)
        {
            var overlaps = new List<(Element, Element, string, double)>();

            try
            {
                FilteredElementCollector collector = new FilteredElementCollector(_doc)
                    .OfCategory(category)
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

                // Compare each pair of elements
                for (int i = 0; i < elements.Count; i++)
                {
                    for (int j = i + 1; j < elements.Count; j++)
                    {
                        var elem1 = elements[i];
                        var elem2 = elements[j];

                        var overlapResult = CheckElementOverlap(elem1, elem2, toleranceFeet);
                        if (overlapResult.HasValue)
                        {
                            overlaps.Add((elem1, elem2, overlapResult.Value.overlapType, overlapResult.Value.distance));
                        }
                    }
                }
            }
            catch
            {
                // Skip this category if error
            }

            return overlaps;
        }

        /// <summary>
        /// Checks if two elements overlap
        /// </summary>
        public (string overlapType, double distance)? CheckElementOverlap(Element elem1, Element elem2, double toleranceFeet)
        {
            try
            {
                // Get locations
                var loc1 = elem1.Location;
                var loc2 = elem2.Location;

                if (loc1 == null || loc2 == null)
                    return null;

                // Point-based elements (columns)
                if (loc1 is LocationPoint lp1 && loc2 is LocationPoint lp2)
                {
                    double distance = lp1.Point.DistanceTo(lp2.Point);
                    if (distance <= toleranceFeet)
                    {
                        if (distance < 0.001) // Nearly exact same point
                            return ("DUPLICATE - Same location", distance);
                        else
                            return ("OVERLAP - Very close", distance);
                    }
                }
                // Curve-based elements (walls, beams)
                else if (loc1 is LocationCurve lc1 && loc2 is LocationCurve lc2)
                {
                    var curve1 = lc1.Curve;
                    var curve2 = lc2.Curve;

                    // Check if curves are nearly identical (same start and end points)
                    var start1 = curve1.GetEndPoint(0);
                    var end1 = curve1.GetEndPoint(1);
                    var start2 = curve2.GetEndPoint(0);
                    var end2 = curve2.GetEndPoint(1);

                    // Check if same direction
                    double distStartStart = start1.DistanceTo(start2);
                    double distEndEnd = end1.DistanceTo(end2);
                    double distStartEnd = start1.DistanceTo(end2);
                    double distEndStart = end1.DistanceTo(start2);

                    // Same direction overlap
                    if (distStartStart <= toleranceFeet && distEndEnd <= toleranceFeet)
                    {
                        double avgDist = (distStartStart + distEndEnd) / 2;
                        if (avgDist < 0.001)
                            return ("DUPLICATE - Identical curve", avgDist);
                        else
                            return ("OVERLAP - Nearly identical", avgDist);
                    }
                    // Opposite direction overlap
                    else if (distStartEnd <= toleranceFeet && distEndStart <= toleranceFeet)
                    {
                        double avgDist = (distStartEnd + distEndStart) / 2;
                        if (avgDist < 0.001)
                            return ("DUPLICATE - Identical curve (reversed)", avgDist);
                        else
                            return ("OVERLAP - Nearly identical (reversed)", avgDist);
                    }

                    // Check for partial overlap (one curve inside another)
                    var midPoint1 = (start1 + end1) / 2;
                    var midPoint2 = (start2 + end2) / 2;
                    double midDistance = midPoint1.DistanceTo(midPoint2);

                    if (midDistance <= toleranceFeet)
                    {
                        // Check if curves are parallel and overlapping
                        double length1 = curve1.Length;
                        double length2 = curve2.Length;

                        if (Math.Abs(length1 - length2) < toleranceFeet * 10)
                        {
                            return ("OVERLAP - Parallel curves at same location", midDistance);
                        }
                    }
                }
                // Bounding box intersection for other elements
                else
                {
                    var bb1 = elem1.get_BoundingBox(null);
                    var bb2 = elem2.get_BoundingBox(null);

                    if (bb1 != null && bb2 != null)
                    {
                        var center1 = (bb1.Min + bb1.Max) / 2;
                        var center2 = (bb2.Min + bb2.Max) / 2;
                        double distance = center1.DistanceTo(center2);

                        // Check if bounding boxes overlap significantly
                        if (BoundingBoxesOverlap(bb1, bb2, toleranceFeet))
                        {
                            if (distance < toleranceFeet)
                                return ("OVERLAP - Same bounding box center", distance);
                        }
                    }
                }

                return null;
            }
            catch
            {
                return null;
            }
        }

        private bool BoundingBoxesOverlap(BoundingBoxXYZ bb1, BoundingBoxXYZ bb2, double tolerance)
        {
            // Check if bounding boxes intersect (with tolerance)
            return bb1.Min.X - tolerance <= bb2.Max.X &&
                   bb1.Max.X + tolerance >= bb2.Min.X &&
                   bb1.Min.Y - tolerance <= bb2.Max.Y &&
                   bb1.Max.Y + tolerance >= bb2.Min.Y &&
                   bb1.Min.Z - tolerance <= bb2.Max.Z &&
                   bb1.Max.Z + tolerance >= bb2.Min.Z;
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
