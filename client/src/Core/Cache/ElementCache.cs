using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Structor.Core.Abstractions;

namespace Structor.Core.Cache
{
    /// <summary>
    /// Caches Revit element types and grids/levels for fast O(1) lookups
    /// FilteredElementCollector is expensive (~200-500ms per query)
    /// This cache reduces repeated lookups to O(1) dictionary access
    /// </summary>
    public class ElementCache : IElementCache
    {
        private readonly Document _doc;
        private bool _isInitialized;

        // Element caches
        private List<Grid> _gridsCache;
        private List<Level> _levelsCache;
        private Dictionary<string, WallType> _wallTypesCache;
        private Dictionary<string, FloorType> _floorTypesCache;
        private Dictionary<string, CeilingType> _ceilingTypesCache;
        private Dictionary<string, FamilySymbol> _doorTypesCache;
        private Dictionary<string, FamilySymbol> _windowTypesCache;
        private Dictionary<string, FamilySymbol> _columnTypesCache;
        private Dictionary<string, FamilySymbol> _beamTypesCache;

        public ElementCache(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
            _isInitialized = false;
        }

        public bool IsInitialized => _isInitialized;

        public IReadOnlyList<Grid> Grids
        {
            get
            {
                EnsureInitialized();
                return _gridsCache;
            }
        }

        public IReadOnlyList<Level> Levels
        {
            get
            {
                EnsureInitialized();
                return _levelsCache;
            }
        }

        public IReadOnlyDictionary<string, WallType> WallTypes
        {
            get
            {
                EnsureInitialized();
                return _wallTypesCache;
            }
        }

        public IReadOnlyDictionary<string, FloorType> FloorTypes
        {
            get
            {
                EnsureInitialized();
                return _floorTypesCache;
            }
        }

        public IReadOnlyDictionary<string, CeilingType> CeilingTypes
        {
            get
            {
                EnsureInitialized();
                return _ceilingTypesCache;
            }
        }

        public IReadOnlyDictionary<string, FamilySymbol> DoorTypes
        {
            get
            {
                EnsureInitialized();
                return _doorTypesCache;
            }
        }

        public IReadOnlyDictionary<string, FamilySymbol> WindowTypes
        {
            get
            {
                EnsureInitialized();
                return _windowTypesCache;
            }
        }

        public IReadOnlyDictionary<string, FamilySymbol> ColumnTypes
        {
            get
            {
                EnsureInitialized();
                return _columnTypesCache;
            }
        }

        public IReadOnlyDictionary<string, FamilySymbol> BeamTypes
        {
            get
            {
                EnsureInitialized();
                return _beamTypesCache;
            }
        }

        public void Initialize()
        {
            if (_isInitialized) return;

            // Cache grids
            _gridsCache = new FilteredElementCollector(_doc)
                .OfCategory(BuiltInCategory.OST_Grids)
                .WhereElementIsNotElementType()
                .Cast<Grid>()
                .ToList();

            // Cache levels (sorted by elevation)
            _levelsCache = new FilteredElementCollector(_doc)
                .OfCategory(BuiltInCategory.OST_Levels)
                .WhereElementIsNotElementType()
                .Cast<Level>()
                .OrderBy(l => l.Elevation)
                .ToList();

            // Cache wall types (dictionary for O(1) lookup)
            _wallTypesCache = new FilteredElementCollector(_doc)
                .OfClass(typeof(WallType))
                .Cast<WallType>()
                .GroupBy(wt => wt.Name.ToLower())
                .ToDictionary(g => g.Key, g => g.First());

            // Cache floor types
            _floorTypesCache = new FilteredElementCollector(_doc)
                .OfClass(typeof(FloorType))
                .Cast<FloorType>()
                .GroupBy(ft => ft.Name.ToLower())
                .ToDictionary(g => g.Key, g => g.First());

            // Cache ceiling types
            _ceilingTypesCache = new FilteredElementCollector(_doc)
                .OfClass(typeof(CeilingType))
                .Cast<CeilingType>()
                .GroupBy(ct => ct.Name.ToLower())
                .ToDictionary(g => g.Key, g => g.First());

            // Cache door family symbols
            _doorTypesCache = new FilteredElementCollector(_doc)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(BuiltInCategory.OST_Doors)
                .Cast<FamilySymbol>()
                .GroupBy(s => s.Name.ToLower())
                .ToDictionary(g => g.Key, g => g.First());

            // Cache window family symbols
            _windowTypesCache = new FilteredElementCollector(_doc)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(BuiltInCategory.OST_Windows)
                .Cast<FamilySymbol>()
                .GroupBy(s => s.Name.ToLower())
                .ToDictionary(g => g.Key, g => g.First());

            // Cache column family symbols
            _columnTypesCache = new FilteredElementCollector(_doc)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(BuiltInCategory.OST_StructuralColumns)
                .Cast<FamilySymbol>()
                .GroupBy(s => s.Name.ToLower())
                .ToDictionary(g => g.Key, g => g.First());

            // Cache beam family symbols
            _beamTypesCache = new FilteredElementCollector(_doc)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(BuiltInCategory.OST_StructuralFraming)
                .Cast<FamilySymbol>()
                .GroupBy(s => s.Name.ToLower())
                .ToDictionary(g => g.Key, g => g.First());

            _isInitialized = true;
        }

        public void Invalidate()
        {
            _isInitialized = false;
            _gridsCache = null;
            _levelsCache = null;
            _wallTypesCache = null;
            _floorTypesCache = null;
            _ceilingTypesCache = null;
            _doorTypesCache = null;
            _windowTypesCache = null;
            _columnTypesCache = null;
            _beamTypesCache = null;
        }

        public Grid FindGrid(string name)
        {
            EnsureInitialized();
            return CacheLookupHelpers.FindGrid(_gridsCache, name);
        }

        public Level FindLevel(string name)
        {
            EnsureInitialized();
            return CacheLookupHelpers.FindLevel(_levelsCache, name);
        }

        public WallType FindWallType(string name)
        {
            EnsureInitialized();
            return CacheLookupHelpers.FindWallType(_wallTypesCache, name);
        }

        public FloorType FindFloorType(string name)
        {
            EnsureInitialized();
            return CacheLookupHelpers.FindFloorType(_floorTypesCache, name);
        }

        public CeilingType FindCeilingType(string name)
        {
            EnsureInitialized();
            return CacheLookupHelpers.FindCeilingType(_ceilingTypesCache, name);
        }

        public FamilySymbol FindDoorType(string name)
        {
            EnsureInitialized();
            return CacheLookupHelpers.FindFamilySymbol(_doorTypesCache, name);
        }

        public FamilySymbol FindWindowType(string name)
        {
            EnsureInitialized();
            return CacheLookupHelpers.FindFamilySymbol(_windowTypesCache, name);
        }

        public FamilySymbol FindColumnType(string name)
        {
            EnsureInitialized();
            return CacheLookupHelpers.FindFamilySymbol(_columnTypesCache, name);
        }

        public FamilySymbol FindBeamType(string name)
        {
            EnsureInitialized();
            return CacheLookupHelpers.FindFamilySymbol(_beamTypesCache, name);
        }

        private void EnsureInitialized()
        {
            if (!_isInitialized)
            {
                Initialize();
            }
        }
    }
}
