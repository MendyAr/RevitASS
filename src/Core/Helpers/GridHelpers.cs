using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;

namespace Structor.Core.Helpers
{
    /// <summary>
    /// Helper methods for working with Revit grids
    /// </summary>
    public static class GridHelpers
    {
        /// <summary>
        /// Get intersection point of two grids
        /// </summary>
        public static XYZ GetGridIntersection(Grid grid1, Grid grid2)
        {
            if (grid1 == null || grid2 == null) return null;

            Curve curve1 = grid1.Curve;
            Curve curve2 = grid2.Curve;

            // Try to find intersection
            SetComparisonResult result = curve1.Intersect(curve2, out IntersectionResultArray intersections);

            if (result == SetComparisonResult.Overlap && intersections != null && intersections.Size > 0)
            {
                return intersections.get_Item(0).XYZPoint;
            }

            // If no direct intersection, extend lines and calculate intersection
            XYZ start1 = curve1.GetEndPoint(0);
            XYZ end1 = curve1.GetEndPoint(1);
            XYZ start2 = curve2.GetEndPoint(0);
            XYZ end2 = curve2.GetEndPoint(1);

            // Direction vectors
            XYZ dir1 = (end1 - start1).Normalize();
            XYZ dir2 = (end2 - start2).Normalize();

            // Project to find closest point (2D intersection in XY plane)
            double denominator = dir1.X * dir2.Y - dir1.Y * dir2.X;
            if (Math.Abs(denominator) < 1e-10)
                return null; // Parallel lines

            double t = ((start2.X - start1.X) * dir2.Y - (start2.Y - start1.Y) * dir2.X) / denominator;

            if (double.IsNaN(t) || double.IsInfinity(t))
                return null;

            XYZ intersection = start1 + t * dir1;
            return new XYZ(intersection.X, intersection.Y, 0);
        }

        /// <summary>
        /// Get bounding box between two grid curves
        /// </summary>
        public static BoundingBoxXYZ GetBoundsBetweenGrids(Curve curve1, Curve curve2)
        {
            if (curve1 == null || curve2 == null) return null;

            // Get all endpoints
            var points = new List<XYZ>
            {
                curve1.GetEndPoint(0),
                curve1.GetEndPoint(1),
                curve2.GetEndPoint(0),
                curve2.GetEndPoint(1)
            };

            // Determine if grids are parallel (along X or Y)
            XYZ dir1 = (curve1.GetEndPoint(1) - curve1.GetEndPoint(0)).Normalize();

            double minX = points.Min(p => p.X);
            double maxX = points.Max(p => p.X);
            double minY = points.Min(p => p.Y);
            double maxY = points.Max(p => p.Y);

            // Check if grids are predominantly vertical (along Y)
            if (Math.Abs(dir1.X) < Math.Abs(dir1.Y))
            {
                // Vertical grids - use X range
                minX = Math.Min(curve1.GetEndPoint(0).X, curve2.GetEndPoint(0).X);
                maxX = Math.Max(curve1.GetEndPoint(0).X, curve2.GetEndPoint(0).X);
            }
            else
            {
                // Horizontal grids - use Y range
                minY = Math.Min(curve1.GetEndPoint(0).Y, curve2.GetEndPoint(0).Y);
                maxY = Math.Max(curve1.GetEndPoint(0).Y, curve2.GetEndPoint(0).Y);
            }

            BoundingBoxXYZ bounds = new BoundingBoxXYZ();
            bounds.Min = new XYZ(minX, minY, -1000);
            bounds.Max = new XYZ(maxX, maxY, 1000);
            return bounds;
        }

        /// <summary>
        /// Check if element is between two grids (using BoundingBox approach)
        /// </summary>
        public static bool IsElementBetweenGrids(Element element, BoundingBoxXYZ gridBounds)
        {
            if (element == null || gridBounds == null) return false;

            BoundingBoxXYZ elementBounds = element.get_BoundingBox(null);
            if (elementBounds == null) return false;

            XYZ elementCenter = (elementBounds.Min + elementBounds.Max) / 2;

            return elementCenter.X >= gridBounds.Min.X && elementCenter.X <= gridBounds.Max.X &&
                   elementCenter.Y >= gridBounds.Min.Y && elementCenter.Y <= gridBounds.Max.Y;
        }

        /// <summary>
        /// Check if element is between two grids (using curve projection approach)
        /// More accurate for non-orthogonal grids
        /// </summary>
        public static bool IsElementBetweenGridCurves(Element element, Curve grid1Curve, Curve grid2Curve)
        {
            if (element == null || grid1Curve == null || grid2Curve == null)
                return false;

            try
            {
                // Get element location
                XYZ point = GetElementCenterPoint(element);
                if (point == null)
                    return false;

                // Project point onto both grid lines
                var param1 = grid1Curve.Project(point);
                var param2 = grid2Curve.Project(point);

                if (param1 == null || param2 == null)
                    return false;

                var projectedPoint1 = param1.XYZPoint;
                var projectedPoint2 = param2.XYZPoint;

                // Calculate distances
                double dist1 = point.DistanceTo(projectedPoint1);
                double dist2 = point.DistanceTo(projectedPoint2);
                double gridDistance = projectedPoint1.DistanceTo(projectedPoint2);

                // Element is "between" if it's reasonably close to both grids
                // and the sum of distances is approximately equal to grid distance
                const double tolerance = 5.0; // 5 feet tolerance
                return (dist1 + dist2) <= (gridDistance + tolerance);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Parse grid intersection notation like "A1", "B-3", "C 2" into XYZ point
        /// Supports formats: "A1", "A-1", "A 1", "1A", "1-A", etc.
        /// </summary>
        /// <param name="point">The grid intersection notation (e.g., "A1")</param>
        /// <param name="grids">List of available grids</param>
        /// <returns>XYZ intersection point or null if not found</returns>
        public static XYZ ParseGridIntersectionNotation(string point, IReadOnlyList<Grid> grids)
        {
            if (string.IsNullOrEmpty(point) || grids == null || grids.Count == 0)
                return null;

            // Remove spaces and dashes, convert to uppercase
            string cleaned = point.Replace(" ", "").Replace("-", "").ToUpper();

            // Split into letter part and number part
            string letterPart = "";
            string numberPart = "";

            foreach (char c in cleaned)
            {
                if (char.IsLetter(c))
                    letterPart += c;
                else if (char.IsDigit(c))
                    numberPart += c;
            }

            if (string.IsNullOrEmpty(letterPart) || string.IsNullOrEmpty(numberPart))
                return null;

            // Find grids by name (try both letter and number as grid names)
            Grid letterGrid = FindGridByName(grids, letterPart);
            Grid numberGrid = FindGridByName(grids, numberPart);

            // If not found, try the opposite
            if (letterGrid == null)
                letterGrid = FindGridByName(grids, numberPart);
            if (numberGrid == null)
                numberGrid = FindGridByName(grids, letterPart);

            if (letterGrid == null || numberGrid == null)
                return null;

            // Get intersection point
            return GetGridIntersection(letterGrid, numberGrid);
        }

        /// <summary>
        /// Find a grid by name (case-insensitive)
        /// </summary>
        private static Grid FindGridByName(IReadOnlyList<Grid> grids, string name)
        {
            if (grids == null || string.IsNullOrEmpty(name)) return null;

            return grids.FirstOrDefault(g =>
                g.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Get center point of an element
        /// </summary>
        public static XYZ GetElementCenterPoint(Element element)
        {
            if (element == null) return null;

            if (element.Location is LocationPoint lp)
            {
                return lp.Point;
            }
            else if (element.Location is LocationCurve lc)
            {
                // Use midpoint of curve
                return (lc.Curve.GetEndPoint(0) + lc.Curve.GetEndPoint(1)) / 2;
            }
            else
            {
                // Try to get bounding box center
                var bbox = element.get_BoundingBox(null);
                if (bbox != null)
                {
                    return (bbox.Min + bbox.Max) / 2;
                }
            }

            return null;
        }
    }
}
