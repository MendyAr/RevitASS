namespace Structor.Core.Helpers
{
    /// <summary>
    /// Unit conversion utilities for Revit API (internal units are feet)
    /// </summary>
    public static class UnitConversions
    {
        /// <summary>
        /// Conversion factor from millimeters to feet
        /// </summary>
        public const double MmPerFoot = 304.8;

        /// <summary>
        /// Conversion factor from meters to feet
        /// </summary>
        public const double MetersPerFoot = 0.3048;

        /// <summary>
        /// Convert millimeters to feet (Revit internal units)
        /// </summary>
        public static double MmToFeet(double mm)
        {
            return mm / MmPerFoot;
        }

        /// <summary>
        /// Convert feet (Revit internal units) to millimeters
        /// </summary>
        public static double FeetToMm(double feet)
        {
            return feet * MmPerFoot;
        }

        /// <summary>
        /// Convert meters to feet (Revit internal units)
        /// </summary>
        public static double MetersToFeet(double meters)
        {
            return meters / MetersPerFoot;
        }

        /// <summary>
        /// Convert feet (Revit internal units) to meters
        /// </summary>
        public static double FeetToMeters(double feet)
        {
            return feet * MetersPerFoot;
        }

        /// <summary>
        /// Format feet value as millimeters (no decimals)
        /// </summary>
        public static string FormatAsMm(double feet)
        {
            return $"{FeetToMm(feet):F0}mm";
        }

        /// <summary>
        /// Format feet value as millimeters with specified decimal places
        /// </summary>
        public static string FormatAsMm(double feet, int decimals)
        {
            return FeetToMm(feet).ToString("F" + decimals) + "mm";
        }

        /// <summary>
        /// Format feet value as millimeters for display (no unit suffix)
        /// </summary>
        public static string FormatAsMmValue(double feet, int decimals = 0)
        {
            return FeetToMm(feet).ToString("F" + decimals);
        }
    }
}
