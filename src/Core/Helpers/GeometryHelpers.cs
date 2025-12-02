using System;
using Autodesk.Revit.DB;

namespace Structor.Core.Helpers
{
    /// <summary>
    /// Helper methods for geometry operations in Revit
    /// </summary>
    public static class GeometryHelpers
    {
        /// <summary>
        /// Check if two bounding boxes overlap (with optional tolerance)
        /// </summary>
        public static bool BoundingBoxesOverlap(BoundingBoxXYZ bb1, BoundingBoxXYZ bb2, double tolerance = 0)
        {
            if (bb1 == null || bb2 == null) return false;

            return bb1.Min.X - tolerance <= bb2.Max.X &&
                   bb1.Max.X + tolerance >= bb2.Min.X &&
                   bb1.Min.Y - tolerance <= bb2.Max.Y &&
                   bb1.Max.Y + tolerance >= bb2.Min.Y &&
                   bb1.Min.Z - tolerance <= bb2.Max.Z &&
                   bb1.Max.Z + tolerance >= bb2.Min.Z;
        }

        /// <summary>
        /// Get center point of a bounding box
        /// </summary>
        public static XYZ GetBoundingBoxCenter(BoundingBoxXYZ bbox)
        {
            if (bbox == null) return null;
            return (bbox.Min + bbox.Max) / 2;
        }

        /// <summary>
        /// Get dimensions of a bounding box (width, depth, height)
        /// </summary>
        public static (double width, double depth, double height) GetBoundingBoxDimensions(BoundingBoxXYZ bbox)
        {
            if (bbox == null) return (0, 0, 0);

            double width = bbox.Max.X - bbox.Min.X;
            double depth = bbox.Max.Y - bbox.Min.Y;
            double height = bbox.Max.Z - bbox.Min.Z;

            return (width, depth, height);
        }

        /// <summary>
        /// Check if a point is inside a bounding box (with optional tolerance)
        /// </summary>
        public static bool IsPointInBoundingBox(XYZ point, BoundingBoxXYZ bbox, double tolerance = 0)
        {
            if (point == null || bbox == null) return false;

            return point.X >= bbox.Min.X - tolerance && point.X <= bbox.Max.X + tolerance &&
                   point.Y >= bbox.Min.Y - tolerance && point.Y <= bbox.Max.Y + tolerance &&
                   point.Z >= bbox.Min.Z - tolerance && point.Z <= bbox.Max.Z + tolerance;
        }

        /// <summary>
        /// Expand a bounding box by a given amount in all directions
        /// </summary>
        public static BoundingBoxXYZ ExpandBoundingBox(BoundingBoxXYZ bbox, double expansion)
        {
            if (bbox == null) return null;

            var expanded = new BoundingBoxXYZ();
            expanded.Min = new XYZ(bbox.Min.X - expansion, bbox.Min.Y - expansion, bbox.Min.Z - expansion);
            expanded.Max = new XYZ(bbox.Max.X + expansion, bbox.Max.Y + expansion, bbox.Max.Z + expansion);
            return expanded;
        }

        /// <summary>
        /// Calculate 2D distance (XY plane only) between two points
        /// </summary>
        public static double Distance2D(XYZ point1, XYZ point2)
        {
            if (point1 == null || point2 == null) return double.MaxValue;

            double dx = point2.X - point1.X;
            double dy = point2.Y - point1.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// Calculate 3D distance between two points
        /// </summary>
        public static double Distance3D(XYZ point1, XYZ point2)
        {
            if (point1 == null || point2 == null) return double.MaxValue;
            return point1.DistanceTo(point2);
        }

        /// <summary>
        /// Get midpoint of a curve
        /// </summary>
        public static XYZ GetCurveMidpoint(Curve curve)
        {
            if (curve == null) return null;
            return (curve.GetEndPoint(0) + curve.GetEndPoint(1)) / 2;
        }

        /// <summary>
        /// Get length of a curve in feet
        /// </summary>
        public static double GetCurveLength(Curve curve)
        {
            return curve?.Length ?? 0;
        }

        /// <summary>
        /// Get direction vector of a curve (normalized)
        /// </summary>
        public static XYZ GetCurveDirection(Curve curve)
        {
            if (curve == null) return null;

            XYZ start = curve.GetEndPoint(0);
            XYZ end = curve.GetEndPoint(1);
            return (end - start).Normalize();
        }

        /// <summary>
        /// Check if two curves are approximately parallel
        /// </summary>
        public static bool AreCurvesParallel(Curve curve1, Curve curve2, double tolerance = 0.01)
        {
            if (curve1 == null || curve2 == null) return false;

            XYZ dir1 = GetCurveDirection(curve1);
            XYZ dir2 = GetCurveDirection(curve2);

            if (dir1 == null || dir2 == null) return false;

            // Check if cross product is near zero (parallel)
            XYZ cross = dir1.CrossProduct(dir2);
            return cross.GetLength() < tolerance;
        }

        /// <summary>
        /// Check if two curves are approximately perpendicular
        /// </summary>
        public static bool AreCurvesPerpendicular(Curve curve1, Curve curve2, double tolerance = 0.01)
        {
            if (curve1 == null || curve2 == null) return false;

            XYZ dir1 = GetCurveDirection(curve1);
            XYZ dir2 = GetCurveDirection(curve2);

            if (dir1 == null || dir2 == null) return false;

            // Check if dot product is near zero (perpendicular)
            double dot = Math.Abs(dir1.DotProduct(dir2));
            return dot < tolerance;
        }

        /// <summary>
        /// Create an XYZ point with Z set to level elevation
        /// </summary>
        public static XYZ CreatePointAtLevel(double x, double y, Level level)
        {
            double elevation = level?.Elevation ?? 0;
            return new XYZ(x, y, elevation);
        }

        /// <summary>
        /// Create an XYZ point from mm coordinates (converted to feet)
        /// </summary>
        public static XYZ CreatePointFromMm(double xMm, double yMm, double zMm)
        {
            return new XYZ(
                UnitConversions.MmToFeet(xMm),
                UnitConversions.MmToFeet(yMm),
                UnitConversions.MmToFeet(zMm)
            );
        }

        /// <summary>
        /// Create a translation vector from mm values (converted to feet)
        /// </summary>
        public static XYZ CreateTranslationFromMm(double deltaXMm, double deltaYMm, double deltaZMm)
        {
            return new XYZ(
                UnitConversions.MmToFeet(deltaXMm),
                UnitConversions.MmToFeet(deltaYMm),
                UnitConversions.MmToFeet(deltaZMm)
            );
        }
    }
}
