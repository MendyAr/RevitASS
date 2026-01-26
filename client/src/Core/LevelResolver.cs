using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.Revit.DB;

namespace Structor.Core
{
    /// <summary>
    /// Unified level name resolver that handles flexible matching for level names.
    /// Supports exact match, partial match, Hebrew names, and numeric patterns.
    /// </summary>
    public static class LevelResolver
    {
        /// <summary>
        /// Finds a level by flexible name matching.
        /// Matching priority:
        /// 1. Exact match (case-insensitive)
        /// 2. Numeric extraction match ("Level 2" matches "קומה 2", "L02", "Floor 2")
        /// 3. Contains match (levelName substring in level.Name)
        /// </summary>
        /// <param name="doc">Revit document</param>
        /// <param name="levelName">User-provided level name (any format)</param>
        /// <returns>Matching Level or null if not found</returns>
        public static Level FindLevel(Document doc, string levelName)
        {
            if (doc == null || string.IsNullOrWhiteSpace(levelName))
                return null;

            var levels = new FilteredElementCollector(doc)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .ToList();

            if (levels.Count == 0)
                return null;

            // 1. Exact match (case-insensitive)
            var exact = levels.FirstOrDefault(l =>
                l.Name.Equals(levelName, StringComparison.OrdinalIgnoreCase));
            if (exact != null)
                return exact;

            // 2. Extract numeric part and match levels by number
            string numericPart = ExtractNumber(levelName);
            if (!string.IsNullOrEmpty(numericPart))
            {
                // Find level whose numeric part matches
                var byNumber = levels.FirstOrDefault(l =>
                    ExtractNumber(l.Name) == numericPart);
                if (byNumber != null)
                    return byNumber;
            }

            // 3. Contains match (levelName in level.Name or vice versa)
            var contains = levels.FirstOrDefault(l =>
                l.Name.IndexOf(levelName, StringComparison.OrdinalIgnoreCase) >= 0);
            if (contains != null)
                return contains;

            // 4. Reverse contains (level.Name in levelName)
            var reverseContains = levels.FirstOrDefault(l =>
                levelName.IndexOf(l.Name, StringComparison.OrdinalIgnoreCase) >= 0);
            if (reverseContains != null)
                return reverseContains;

            return null;
        }

        /// <summary>
        /// Finds a level by ID.
        /// </summary>
        /// <param name="doc">Revit document</param>
        /// <param name="levelId">Level element ID</param>
        /// <returns>Level or null if not found</returns>
        public static Level FindLevelById(Document doc, ElementId levelId)
        {
            if (doc == null || levelId == null || levelId == ElementId.InvalidElementId)
                return null;

            return doc.GetElement(levelId) as Level;
        }

        /// <summary>
        /// Gets all levels in the document, sorted by elevation.
        /// </summary>
        /// <param name="doc">Revit document</param>
        /// <returns>List of levels sorted by elevation (lowest first)</returns>
        public static List<Level> GetAllLevels(Document doc)
        {
            if (doc == null)
                return new List<Level>();

            return new FilteredElementCollector(doc)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .OrderBy(l => l.Elevation)
                .ToList();
        }

        /// <summary>
        /// Extracts the first numeric sequence from text.
        /// Examples:
        /// - "Level 2" → "2"
        /// - "קומה 3" → "3"
        /// - "L01" → "1" (leading zeros stripped)
        /// - "Ground" → null
        /// </summary>
        private static string ExtractNumber(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;

            var match = Regex.Match(text, @"\d+");
            if (!match.Success)
                return null;

            // Strip leading zeros for consistent matching
            // "01" → "1", "02" → "2", etc.
            string number = match.Value.TrimStart('0');

            // Handle case where number is all zeros (e.g., "00" → "0")
            return string.IsNullOrEmpty(number) ? "0" : number;
        }
    }
}
