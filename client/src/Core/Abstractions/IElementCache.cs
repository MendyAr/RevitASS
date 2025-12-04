using System.Collections.Generic;
using Autodesk.Revit.DB;

namespace Structor.Core.Abstractions
{
    /// <summary>
    /// Interface for caching Revit element lookups
    /// Caches expensive FilteredElementCollector results
    /// </summary>
    public interface IElementCache
    {
        /// <summary>
        /// Initialize the cache (load all element types)
        /// </summary>
        void Initialize();

        /// <summary>
        /// Invalidate and clear the cache
        /// Call after creating new grids, levels, or types
        /// </summary>
        void Invalidate();

        /// <summary>
        /// Check if cache is initialized
        /// </summary>
        bool IsInitialized { get; }

        // Grid lookups
        IReadOnlyList<Grid> Grids { get; }
        Grid FindGrid(string name);

        // Level lookups
        IReadOnlyList<Level> Levels { get; }
        Level FindLevel(string name);

        // Type lookups
        WallType FindWallType(string name);
        FloorType FindFloorType(string name);
        CeilingType FindCeilingType(string name);
        FamilySymbol FindDoorType(string name);
        FamilySymbol FindWindowType(string name);
        FamilySymbol FindColumnType(string name);
        FamilySymbol FindBeamType(string name);

        // Get all types for listing
        IReadOnlyDictionary<string, WallType> WallTypes { get; }
        IReadOnlyDictionary<string, FloorType> FloorTypes { get; }
        IReadOnlyDictionary<string, CeilingType> CeilingTypes { get; }
        IReadOnlyDictionary<string, FamilySymbol> DoorTypes { get; }
        IReadOnlyDictionary<string, FamilySymbol> WindowTypes { get; }
        IReadOnlyDictionary<string, FamilySymbol> ColumnTypes { get; }
        IReadOnlyDictionary<string, FamilySymbol> BeamTypes { get; }
    }
}
