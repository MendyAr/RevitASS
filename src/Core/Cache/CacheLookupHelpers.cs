using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;

namespace Structor.Core.Cache
{
    /// <summary>
    /// Static helper methods for looking up elements in cached collections
    /// Provides fuzzy matching and partial name matching
    /// </summary>
    public static class CacheLookupHelpers
    {
        /// <summary>
        /// Find a grid by name (case-insensitive)
        /// </summary>
        public static Grid FindGrid(IReadOnlyList<Grid> grids, string name)
        {
            if (string.IsNullOrEmpty(name) || grids == null) return null;

            return grids.FirstOrDefault(g =>
                g.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Find a level by name (case-insensitive, supports partial matching)
        /// </summary>
        public static Level FindLevel(IReadOnlyList<Level> levels, string name)
        {
            if (string.IsNullOrEmpty(name) || levels == null) return null;

            // Try exact match first
            var exact = levels.FirstOrDefault(l =>
                l.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (exact != null) return exact;

            // Try partial match (level name contains search term)
            return levels.FirstOrDefault(l =>
                l.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>
        /// Find a wall type by name with fuzzy matching
        /// Supports Hebrew/English keywords for structural walls
        /// </summary>
        public static WallType FindWallType(IReadOnlyDictionary<string, WallType> wallTypes, string name)
        {
            if (wallTypes == null || wallTypes.Count == 0) return null;

            // Return first available if no name specified
            if (string.IsNullOrEmpty(name))
                return wallTypes.Values.FirstOrDefault();

            var key = name.ToLower();

            // Exact match
            if (wallTypes.TryGetValue(key, out var exact))
                return exact;

            // Partial match with keyword support
            return wallTypes.Values.FirstOrDefault(wt =>
                wt.Name.ToLower().Contains(key) ||
                (key.Contains("structural") && wt.Name.ToLower().Contains("concrete")) ||
                (key.Contains("concrete") && wt.Name.ToLower().Contains("בטון")) ||
                (key.Contains("בטון") && wt.Name.ToLower().Contains("concrete")));
        }

        /// <summary>
        /// Find a floor type by name
        /// </summary>
        public static FloorType FindFloorType(IReadOnlyDictionary<string, FloorType> floorTypes, string name)
        {
            if (floorTypes == null || floorTypes.Count == 0) return null;

            if (string.IsNullOrEmpty(name))
                return floorTypes.Values.FirstOrDefault();

            var key = name.ToLower();

            if (floorTypes.TryGetValue(key, out var exact))
                return exact;

            return floorTypes.Values.FirstOrDefault(ft =>
                ft.Name.ToLower().Contains(key));
        }

        /// <summary>
        /// Find a ceiling type by name
        /// </summary>
        public static CeilingType FindCeilingType(IReadOnlyDictionary<string, CeilingType> ceilingTypes, string name)
        {
            if (ceilingTypes == null || ceilingTypes.Count == 0) return null;

            if (string.IsNullOrEmpty(name))
                return ceilingTypes.Values.FirstOrDefault();

            var key = name.ToLower();

            if (ceilingTypes.TryGetValue(key, out var exact))
                return exact;

            return ceilingTypes.Values.FirstOrDefault(ct =>
                ct.Name.ToLower().Contains(key));
        }

        /// <summary>
        /// Find a family symbol by name (for doors, windows, columns, beams)
        /// Searches both symbol name and family name
        /// </summary>
        public static FamilySymbol FindFamilySymbol(IReadOnlyDictionary<string, FamilySymbol> symbols, string name)
        {
            if (symbols == null || symbols.Count == 0) return null;

            if (string.IsNullOrEmpty(name))
                return symbols.Values.FirstOrDefault();

            var key = name.ToLower();

            if (symbols.TryGetValue(key, out var exact))
                return exact;

            return symbols.Values.FirstOrDefault(s =>
                s.Name.ToLower().Contains(key) ||
                s.FamilyName.ToLower().Contains(key));
        }

        /// <summary>
        /// Get all available level names (for error messages)
        /// </summary>
        public static IEnumerable<string> GetLevelNames(IReadOnlyList<Level> levels)
        {
            if (levels == null) yield break;
            foreach (var level in levels)
            {
                yield return level.Name;
            }
        }

        /// <summary>
        /// Get all available grid names (for error messages)
        /// </summary>
        public static IEnumerable<string> GetGridNames(IReadOnlyList<Grid> grids)
        {
            if (grids == null) yield break;
            foreach (var grid in grids.OrderBy(g => g.Name))
            {
                yield return grid.Name;
            }
        }

        /// <summary>
        /// Get all available type names from a dictionary (for error messages)
        /// </summary>
        public static IEnumerable<string> GetTypeNames<T>(IReadOnlyDictionary<string, T> types) where T : Element
        {
            if (types == null) yield break;
            foreach (var type in types.Values)
            {
                yield return type.Name;
            }
        }
    }
}
