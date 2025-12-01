using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RevitGeminiChat.Commands
{
    /// <summary>
    /// Executes command functions in Revit (create, modify, delete)
    /// </summary>
    public class CommandExecutor
    {
        private readonly UIDocument _uidoc;
        private readonly Document _doc;

        // === CACHE SYSTEM for Performance Optimization ===
        // FilteredElementCollector is expensive - cache results!
        private List<Grid> _gridsCache;
        private List<Level> _levelsCache;
        private Dictionary<string, WallType> _wallTypesCache;
        private Dictionary<string, FloorType> _floorTypesCache;
        private Dictionary<string, CeilingType> _ceilingTypesCache;
        private Dictionary<string, FamilySymbol> _doorTypesCache;
        private Dictionary<string, FamilySymbol> _windowTypesCache;
        private Dictionary<string, FamilySymbol> _columnTypesCache;
        private Dictionary<string, FamilySymbol> _beamTypesCache;
        private bool _cacheInitialized = false;

        public CommandExecutor(UIDocument uidoc)
        {
            _uidoc = uidoc ?? throw new ArgumentNullException(nameof(uidoc));
            _doc = uidoc.Document;
            InitializeCache();
        }

        /// <summary>
        /// Initialize cache - runs once, saves ~200-500ms per operation
        /// </summary>
        private void InitializeCache()
        {
            if (_cacheInitialized) return;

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

            _cacheInitialized = true;
        }

        /// <summary>
        /// Invalidate cache - call after creating new grids/levels/types
        /// </summary>
        public void InvalidateCache()
        {
            _cacheInitialized = false;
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

        // === Cache Lookup Helpers ===

        private Grid FindGrid(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            return _gridsCache.FirstOrDefault(g =>
                g.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        private Level FindLevel(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            return _levelsCache.FirstOrDefault(l =>
                l.Name.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                l.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private WallType FindWallType(string name)
        {
            if (string.IsNullOrEmpty(name))
                return _wallTypesCache.Values.FirstOrDefault();

            var key = name.ToLower();

            // Exact match
            if (_wallTypesCache.TryGetValue(key, out var exact))
                return exact;

            // Partial match for keywords
            return _wallTypesCache.Values.FirstOrDefault(wt =>
                wt.Name.ToLower().Contains(key) ||
                (key.Contains("structural") && wt.Name.ToLower().Contains("concrete")) ||
                (key.Contains("concrete") && wt.Name.ToLower().Contains("בטון")) ||
                (key.Contains("בטון") && wt.Name.ToLower().Contains("concrete")));
        }

        private FloorType FindFloorType(string name)
        {
            if (string.IsNullOrEmpty(name))
                return _floorTypesCache.Values.FirstOrDefault();

            var key = name.ToLower();
            if (_floorTypesCache.TryGetValue(key, out var exact))
                return exact;

            return _floorTypesCache.Values.FirstOrDefault(ft =>
                ft.Name.ToLower().Contains(key));
        }

        private CeilingType FindCeilingType(string name)
        {
            if (string.IsNullOrEmpty(name))
                return _ceilingTypesCache.Values.FirstOrDefault();

            var key = name.ToLower();
            if (_ceilingTypesCache.TryGetValue(key, out var exact))
                return exact;

            return _ceilingTypesCache.Values.FirstOrDefault(ct =>
                ct.Name.ToLower().Contains(key));
        }

        private FamilySymbol FindDoorType(string name)
        {
            if (string.IsNullOrEmpty(name))
                return _doorTypesCache.Values.FirstOrDefault();

            var key = name.ToLower();
            if (_doorTypesCache.TryGetValue(key, out var exact))
                return exact;

            return _doorTypesCache.Values.FirstOrDefault(s =>
                s.Name.ToLower().Contains(key) || s.FamilyName.ToLower().Contains(key));
        }

        private FamilySymbol FindWindowType(string name)
        {
            if (string.IsNullOrEmpty(name))
                return _windowTypesCache.Values.FirstOrDefault();

            var key = name.ToLower();
            if (_windowTypesCache.TryGetValue(key, out var exact))
                return exact;

            return _windowTypesCache.Values.FirstOrDefault(s =>
                s.Name.ToLower().Contains(key) || s.FamilyName.ToLower().Contains(key));
        }

        private FamilySymbol FindColumnType(string name)
        {
            if (string.IsNullOrEmpty(name))
                return _columnTypesCache.Values.FirstOrDefault();

            var key = name.ToLower();
            if (_columnTypesCache.TryGetValue(key, out var exact))
                return exact;

            return _columnTypesCache.Values.FirstOrDefault(s =>
                s.Name.ToLower().Contains(key) || s.FamilyName.ToLower().Contains(key));
        }

        private FamilySymbol FindBeamType(string name)
        {
            if (string.IsNullOrEmpty(name))
                return _beamTypesCache.Values.FirstOrDefault();

            var key = name.ToLower();
            if (_beamTypesCache.TryGetValue(key, out var exact))
                return exact;

            return _beamTypesCache.Values.FirstOrDefault(s =>
                s.Name.ToLower().Contains(key) || s.FamilyName.ToLower().Contains(key));
        }

        /// <summary>
        /// Create a wall between two grids or two grid intersections
        /// Supports three modes:
        /// 1. Single level with height: levelName + height
        /// 2. Multi-level: baseLevelName + topLevelName
        /// 3. Grid intersections: startPoint (e.g. "A1") and endPoint (e.g. "A3")
        /// </summary>
        public string CreateWall(string gridStart, string gridEnd, string levelName, double? height,
                                  string baseLevelName, string topLevelName, string wallType = null,
                                  string startPoint = null, string endPoint = null)
        {
            try
            {
                XYZ wallStartPoint = null;
                XYZ wallEndPoint = null;
                string locationInfo;

                // Mode 3: Grid intersections (e.g., "A1" to "A3")
                if (!string.IsNullOrEmpty(startPoint) && !string.IsNullOrEmpty(endPoint))
                {
                    // Parse grid intersection notation (e.g., "A1" = Grid A ∩ Grid 1)
                    var startIntersection = ParseGridIntersection(startPoint);
                    var endIntersection = ParseGridIntersection(endPoint);

                    if (startIntersection == null)
                        return $"Error: Could not parse start point '{startPoint}'. Use format like 'A1' (Grid A intersects Grid 1)";
                    if (endIntersection == null)
                        return $"Error: Could not parse end point '{endPoint}'. Use format like 'A3' (Grid A intersects Grid 3)";

                    wallStartPoint = startIntersection;
                    wallEndPoint = endIntersection;
                    locationInfo = $"From point {startPoint} to {endPoint}";
                }
                // Mode 1 & 2: Between two parallel grids
                else if (!string.IsNullOrEmpty(gridStart) && !string.IsNullOrEmpty(gridEnd))
                {
                    var startGrid = FindGrid(gridStart);
                    var endGrid = FindGrid(gridEnd);

                    if (startGrid == null)
                        return $"Error: Grid '{gridStart}' not found";
                    if (endGrid == null)
                        return $"Error: Grid '{gridEnd}' not found";

                    // Get grid curves
                    Curve startCurve = startGrid.Curve;
                    Curve endCurve = endGrid.Curve;

                    // Get midpoint of each grid
                    wallStartPoint = (startCurve.GetEndPoint(0) + startCurve.GetEndPoint(1)) / 2;
                    wallEndPoint = (endCurve.GetEndPoint(0) + endCurve.GetEndPoint(1)) / 2;
                    locationInfo = $"Between grid {gridStart} and {gridEnd}";
                }
                else
                {
                    return "Error: Must provide either (gridStart + gridEnd) OR (startPoint + endPoint)";
                }

                // Determine base level and wall height using cached levels
                Level baseLevel = null;
                Level topLevel = null;
                double heightFeet;
                string resultInfo;

                // Multi-level wall (baseLevelName + topLevelName)
                if (!string.IsNullOrEmpty(baseLevelName) && !string.IsNullOrEmpty(topLevelName))
                {
                    baseLevel = FindLevel(baseLevelName);
                    topLevel = FindLevel(topLevelName);

                    if (baseLevel == null)
                        return $"Error: Base level '{baseLevelName}' not found";
                    if (topLevel == null)
                        return $"Error: Top level '{topLevelName}' not found";

                    // Calculate height from level elevations
                    heightFeet = topLevel.Elevation - baseLevel.Elevation;
                    if (heightFeet <= 0)
                        return $"Error: Top level must be above base level. Base: {baseLevel.Elevation * 304.8:F0}mm, Top: {topLevel.Elevation * 304.8:F0}mm";

                    resultInfo = $"Base Level: {baseLevel.Name}\nTop Level: {topLevel.Name}\nHeight: {(heightFeet * 304.8):F0}mm";
                }
                // Single level with height
                else if (!string.IsNullOrEmpty(levelName) && height.HasValue)
                {
                    baseLevel = FindLevel(levelName);

                    if (baseLevel == null)
                        return $"Error: Level '{levelName}' not found";

                    heightFeet = height.Value / 304.8;
                    resultInfo = $"Level: {baseLevel.Name}\nHeight: {height.Value}mm";
                }
                else
                {
                    return "Error: Must provide either (levelName + height) OR (baseLevelName + topLevelName)";
                }

                // Get wall type from cache (O(1) lookup instead of new Collector)
                WallType wallTypeElement = FindWallType(wallType);

                if (wallTypeElement == null)
                    return "Error: No wall type found in project";

                // Adjust Z coordinate to base level elevation
                double levelElevation = baseLevel.Elevation;
                wallStartPoint = new XYZ(wallStartPoint.X, wallStartPoint.Y, levelElevation);
                wallEndPoint = new XYZ(wallEndPoint.X, wallEndPoint.Y, levelElevation);

                // Check if points are the same
                if (wallStartPoint.DistanceTo(wallEndPoint) < 0.001)
                    return "Error: Start and end points are the same. Wall must have length.";

                // Create line for wall
                Line wallLine = Line.CreateBound(wallStartPoint, wallEndPoint);

                using (Transaction trans = new Transaction(_doc, "Create Wall"))
                {
                    trans.Start();

                    // Create wall
                    Wall wall = Wall.Create(_doc, wallLine, wallTypeElement.Id, baseLevel.Id, heightFeet, 0, false, false);

                    // If multi-level mode, set top constraint to top level
                    if (topLevel != null)
                    {
                        Parameter topConstraint = wall.get_Parameter(BuiltInParameter.WALL_HEIGHT_TYPE);
                        if (topConstraint != null && !topConstraint.IsReadOnly)
                        {
                            topConstraint.Set(topLevel.Id);
                        }
                    }

                    trans.Commit();

                    return $"✅ Wall created successfully\n" +
                           $"Location: {locationInfo}\n" +
                           $"Wall ID: {wall.Id.Value}\n" +
                           $"Wall Type: {wallTypeElement.Name}\n" +
                           $"{resultInfo}\n" +
                           $"Length: {(wallLine.Length * 304.8):F0}mm";
                }
            }
            catch (Exception ex)
            {
                return $"Error creating wall: {ex.Message}";
            }
        }

        /// <summary>
        /// Modify an element parameter
        /// </summary>
        public string ModifyElementParameter(string elementIdStr, string parameterName, string newValue)
        {
            try
            {
                if (!long.TryParse(elementIdStr, out long elementIdValue))
                    return $"Error: Invalid element ID '{elementIdStr}'";

                ElementId elementId = new ElementId(elementIdValue);
                Element element = _doc.GetElement(elementId);

                if (element == null)
                    return $"Error: Element with ID {elementIdStr} not found";

                using (Transaction trans = new Transaction(_doc, "Modify Parameter"))
                {
                    trans.Start();

                    // Find parameter by name
                    Parameter param = element.LookupParameter(parameterName);

                    if (param == null)
                        return $"Error: Parameter '{parameterName}' not found on element {elementIdStr}";

                    if (param.IsReadOnly)
                        return $"Error: Parameter '{parameterName}' is read-only";

                    // Set parameter value based on type
                    bool success = false;
                    switch (param.StorageType)
                    {
                        case StorageType.String:
                            success = param.Set(newValue);
                            break;

                        case StorageType.Integer:
                            if (int.TryParse(newValue, out int intValue))
                                success = param.Set(intValue);
                            break;

                        case StorageType.Double:
                            if (double.TryParse(newValue, out double doubleValue))
                            {
                                // Convert to feet if it's a length parameter
                                if (param.GetUnitTypeId()?.TypeId == "autodesk.spec.aec:length-2.0.0")
                                    doubleValue = doubleValue / 304.8; // mm to feet

                                success = param.Set(doubleValue);
                            }
                            break;

                        case StorageType.ElementId:
                            if (long.TryParse(newValue, out long idValue))
                                success = param.Set(new ElementId(idValue));
                            break;
                    }

                    if (!success)
                    {
                        trans.RollBack();
                        return $"Error: Failed to set parameter '{parameterName}' to value '{newValue}'";
                    }

                    trans.Commit();

                    return $"✅ Parameter '{parameterName}' modified successfully\n" +
                           $"Element ID: {elementIdStr}\n" +
                           $"New value: {newValue}";
                }
            }
            catch (Exception ex)
            {
                return $"Error modifying parameter: {ex.Message}";
            }
        }

        /// <summary>
        /// Delete an element
        /// </summary>
        public string DeleteElement(string elementIdStr)
        {
            try
            {
                if (!long.TryParse(elementIdStr, out long elementIdValue))
                    return $"Error: Invalid element ID '{elementIdStr}'";

                ElementId elementId = new ElementId(elementIdValue);
                Element element = _doc.GetElement(elementId);

                if (element == null)
                    return $"Error: Element with ID {elementIdStr} not found";

                string elementInfo = $"{element.Category?.Name ?? "Unknown"} (ID: {elementIdStr})";

                using (Transaction trans = new Transaction(_doc, "Delete Element"))
                {
                    trans.Start();

                    _doc.Delete(elementId);

                    trans.Commit();

                    return $"✅ Element deleted successfully: {elementInfo}";
                }
            }
            catch (Exception ex)
            {
                return $"Error deleting element: {ex.Message}";
            }
        }

        /// <summary>
        /// Move an element in 3D space
        /// </summary>
        public string MoveElement(string elementIdStr, double deltaX, double deltaY, double deltaZ)
        {
            try
            {
                if (!long.TryParse(elementIdStr, out long elementIdValue))
                    return $"Error: Invalid element ID '{elementIdStr}'";

                ElementId elementId = new ElementId(elementIdValue);
                Element element = _doc.GetElement(elementId);

                if (element == null)
                    return $"Error: Element with ID {elementIdStr} not found";

                // Convert mm to feet
                double deltaXFeet = deltaX / 304.8;
                double deltaYFeet = deltaY / 304.8;
                double deltaZFeet = deltaZ / 304.8;

                XYZ translation = new XYZ(deltaXFeet, deltaYFeet, deltaZFeet);

                using (Transaction trans = new Transaction(_doc, "Move Element"))
                {
                    trans.Start();

                    ElementTransformUtils.MoveElement(_doc, elementId, translation);

                    trans.Commit();

                    string elementInfo = $"{element.Category?.Name ?? "Unknown"} (ID: {elementIdStr})";

                    return $"✅ Element moved successfully: {elementInfo}\n" +
                           $"Delta X: {deltaX}mm\n" +
                           $"Delta Y: {deltaY}mm\n" +
                           $"Delta Z: {deltaZ}mm";
                }
            }
            catch (Exception ex)
            {
                return $"Error moving element: {ex.Message}";
            }
        }

        /// <summary>
        /// Create a door in a wall
        /// </summary>
        public string CreateDoor(string wallId, double positionAlongWall, string levelName, string doorType = null)
        {
            try
            {
                if (!long.TryParse(wallId, out long wallIdValue))
                    return $"Error: Invalid wall ID '{wallId}'";

                ElementId elemId = new ElementId(wallIdValue);
                Wall wall = _doc.GetElement(elemId) as Wall;

                if (wall == null)
                    return $"Error: Wall with ID {wallId} not found";

                // Find level from cache
                Level level = FindLevel(levelName);

                if (level == null)
                    return $"Error: Level '{levelName}' not found";

                // Find door family symbol from cache
                FamilySymbol doorSymbol = FindDoorType(doorType);

                if (doorSymbol == null)
                    return "Error: No door family found in project. Please load a door family first.";

                // Get wall location curve
                LocationCurve wallLocation = wall.Location as LocationCurve;
                if (wallLocation == null)
                    return "Error: Wall has no location curve";

                Curve wallCurve = wallLocation.Curve;

                // Calculate position along wall (convert from mm to feet and normalize)
                double wallLength = wallCurve.Length;
                double positionFeet = (positionAlongWall / 304.8) / wallLength;
                positionFeet = Math.Max(0.1, Math.Min(0.9, positionFeet)); // Clamp between 10% and 90%

                XYZ insertPoint = wallCurve.Evaluate(positionFeet, true);

                using (Transaction trans = new Transaction(_doc, "Create Door"))
                {
                    trans.Start();

                    // Activate symbol if not active
                    if (!doorSymbol.IsActive)
                        doorSymbol.Activate();

                    // Create door instance
                    FamilyInstance door = _doc.Create.NewFamilyInstance(
                        insertPoint,
                        doorSymbol,
                        wall,
                        level,
                        Autodesk.Revit.DB.Structure.StructuralType.NonStructural
                    );

                    trans.Commit();

                    return $"✅ Door created successfully\n" +
                           $"Door ID: {door.Id.Value}\n" +
                           $"Type: {doorSymbol.Name}\n" +
                           $"Wall: {wall.Name ?? "ID " + wallId}\n" +
                           $"Position: {positionAlongWall}mm from start";
                }
            }
            catch (Exception ex)
            {
                return $"Error creating door: {ex.Message}";
            }
        }

        /// <summary>
        /// Create a window in a wall
        /// </summary>
        public string CreateWindow(string wallId, double positionAlongWall, double sillHeight, string levelName, string windowType = null)
        {
            try
            {
                if (!long.TryParse(wallId, out long wallIdValue))
                    return $"Error: Invalid wall ID '{wallId}'";

                ElementId elemId = new ElementId(wallIdValue);
                Wall wall = _doc.GetElement(elemId) as Wall;

                if (wall == null)
                    return $"Error: Wall with ID {wallId} not found";

                // Find level from cache
                Level level = FindLevel(levelName);

                if (level == null)
                    return $"Error: Level '{levelName}' not found";

                // Find window family symbol from cache
                FamilySymbol windowSymbol = FindWindowType(windowType);

                if (windowSymbol == null)
                    return "Error: No window family found in project. Please load a window family first.";

                // Get wall location curve
                LocationCurve wallLocation = wall.Location as LocationCurve;
                if (wallLocation == null)
                    return "Error: Wall has no location curve";

                Curve wallCurve = wallLocation.Curve;

                // Calculate position
                double wallLength = wallCurve.Length;
                double positionFeet = (positionAlongWall / 304.8) / wallLength;
                positionFeet = Math.Max(0.1, Math.Min(0.9, positionFeet));

                XYZ insertPoint = wallCurve.Evaluate(positionFeet, true);

                // Add sill height (convert mm to feet)
                insertPoint = new XYZ(insertPoint.X, insertPoint.Y, insertPoint.Z + (sillHeight / 304.8));

                using (Transaction trans = new Transaction(_doc, "Create Window"))
                {
                    trans.Start();

                    // Activate symbol if not active
                    if (!windowSymbol.IsActive)
                        windowSymbol.Activate();

                    // Create window instance
                    FamilyInstance window = _doc.Create.NewFamilyInstance(
                        insertPoint,
                        windowSymbol,
                        wall,
                        level,
                        Autodesk.Revit.DB.Structure.StructuralType.NonStructural
                    );

                    // Set sill height parameter if exists
                    Parameter sillParam = window.LookupParameter("Sill Height");
                    if (sillParam != null && !sillParam.IsReadOnly)
                    {
                        sillParam.Set(sillHeight / 304.8);
                    }

                    trans.Commit();

                    return $"✅ Window created successfully\n" +
                           $"Window ID: {window.Id.Value}\n" +
                           $"Type: {windowSymbol.Name}\n" +
                           $"Wall: {wall.Name ?? "ID " + wallId}\n" +
                           $"Position: {positionAlongWall}mm from start\n" +
                           $"Sill Height: {sillHeight}mm";
                }
            }
            catch (Exception ex)
            {
                return $"Error creating window: {ex.Message}";
            }
        }

        /// <summary>
        /// Create a floor by level and boundary points
        /// </summary>
        public string CreateFloor(string levelName, string boundaryPoints, string floorType = null)
        {
            try
            {
                // Find level from cache
                Level level = FindLevel(levelName);

                if (level == null)
                    return $"Error: Level '{levelName}' not found";

                // Parse boundary points (format: "x1,y1;x2,y2;x3,y3" in mm)
                var points = new List<XYZ>();
                string[] pointPairs = boundaryPoints.Split(';');

                foreach (var pair in pointPairs)
                {
                    string[] coords = pair.Trim().Split(',');
                    if (coords.Length == 2)
                    {
                        if (double.TryParse(coords[0], out double x) && double.TryParse(coords[1], out double y))
                        {
                            // Convert mm to feet
                            points.Add(new XYZ(x / 304.8, y / 304.8, level.Elevation));
                        }
                    }
                }

                if (points.Count < 3)
                    return "Error: Need at least 3 points to create a floor";

                // Find floor type from cache
                FloorType floorTypeElement = FindFloorType(floorType);

                if (floorTypeElement == null)
                    return "Error: No floor type found in project";

                using (Transaction trans = new Transaction(_doc, "Create Floor"))
                {
                    trans.Start();

                    // Create curve loop for boundary
                    List<Curve> curves = new List<Curve>();
                    for (int i = 0; i < points.Count; i++)
                    {
                        XYZ p1 = points[i];
                        XYZ p2 = points[(i + 1) % points.Count];
                        curves.Add(Line.CreateBound(p1, p2));
                    }
                    CurveLoop curveLoop = CurveLoop.Create(curves);

                    // Create floor
                    Floor floor = Floor.Create(_doc, new List<CurveLoop> { curveLoop }, floorTypeElement.Id, level.Id);

                    trans.Commit();

                    return $"✅ Floor created successfully\n" +
                           $"Floor ID: {floor.Id.Value}\n" +
                           $"Type: {floorTypeElement.Name}\n" +
                           $"Level: {levelName}\n" +
                           $"Boundary points: {points.Count}";
                }
            }
            catch (Exception ex)
            {
                return $"Error creating floor: {ex.Message}";
            }
        }

        /// <summary>
        /// Delete multiple elements by filter criteria
        /// </summary>
        public string DeleteElementsByFilter(string categoryName, string levelName = null, string wallFunction = null, bool dryRun = true)
        {
            try
            {
                // Map category name to BuiltInCategory
                BuiltInCategory? builtInCategory = GetBuiltInCategory(categoryName);
                if (builtInCategory == null)
                    return $"Error: Unknown category '{categoryName}'. Supported categories: Walls, Doors, Windows, Floors, Rooms, Structural Columns, Structural Framing";

                // Start with base collector
                FilteredElementCollector collector = new FilteredElementCollector(_doc)
                    .OfCategory(builtInCategory.Value)
                    .WhereElementIsNotElementType();

                // Apply level filter if specified (use cache)
                Level level = null;
                if (!string.IsNullOrEmpty(levelName))
                {
                    level = FindLevel(levelName);

                    if (level == null)
                        return $"Error: Level '{levelName}' not found";

                    collector = collector.WherePasses(new ElementLevelFilter(level.Id));
                }

                List<Element> elementsToDelete = collector.ToList();

                // Apply wall function filter if specified and category is Walls
                if (builtInCategory == BuiltInCategory.OST_Walls && !string.IsNullOrEmpty(wallFunction) && wallFunction != "all")
                {
                    bool filterStructural = wallFunction.ToLower() == "structural";
                    elementsToDelete = elementsToDelete
                        .Where(e => e is Wall wall && IsStructuralWall(wall) == filterStructural)
                        .ToList();
                }

                if (elementsToDelete.Count == 0)
                {
                    string filterInfo = string.IsNullOrEmpty(levelName) ? "" : $" on level '{levelName}'";
                    string wallInfo = string.IsNullOrEmpty(wallFunction) || wallFunction == "all" ? "" : $" ({wallFunction})";
                    return $"No {categoryName}{wallInfo} found{filterInfo} to delete.";
                }

                // Dry run - just return count
                if (dryRun)
                {
                    string filterInfo = string.IsNullOrEmpty(levelName) ? "" : $" on level '{levelName}'";
                    string wallInfo = string.IsNullOrEmpty(wallFunction) || wallFunction == "all" ? "" : $" ({wallFunction})";

                    // Build sample list (first 5 elements)
                    var sampleElements = elementsToDelete.Take(5).Select(e =>
                        $"  - ID: {e.Id.Value}, Type: {GetElementTypeName(e)}").ToList();
                    string sampleList = string.Join("\n", sampleElements);
                    if (elementsToDelete.Count > 5)
                        sampleList += $"\n  ... and {elementsToDelete.Count - 5} more";

                    return $"🔍 DRY RUN: Found {elementsToDelete.Count} {categoryName}{wallInfo}{filterInfo} that would be deleted:\n{sampleList}\n\n" +
                           $"⚠️ To actually delete these elements, set dryRun to false.";
                }

                // Actually delete elements - use batch delete for performance
                using (Transaction trans = new Transaction(_doc, $"Delete {categoryName}"))
                {
                    trans.Start();

                    // Batch delete - much faster than deleting one by one!
                    ICollection<ElementId> idsToDelete = elementsToDelete.Select(e => e.Id).ToList();
                    int totalCount = idsToDelete.Count;

                    try
                    {
                        _doc.Delete(idsToDelete);
                        trans.Commit();

                        string filterInfo = string.IsNullOrEmpty(levelName) ? "" : $" from level '{levelName}'";
                        string wallInfo = string.IsNullOrEmpty(wallFunction) || wallFunction == "all" ? "" : $" ({wallFunction})";
                        return $"✅ Successfully deleted {totalCount} {categoryName}{wallInfo}{filterInfo}";
                    }
                    catch (Exception ex)
                    {
                        trans.RollBack();
                        return $"Error during batch delete: {ex.Message}";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error deleting elements: {ex.Message}";
            }
        }

        /// <summary>
        /// Map category name string to BuiltInCategory
        /// </summary>
        private BuiltInCategory? GetBuiltInCategory(string categoryName)
        {
            switch (categoryName.ToLower())
            {
                case "walls":
                case "wall":
                case "קירות":
                case "קיר":
                    return BuiltInCategory.OST_Walls;
                case "doors":
                case "door":
                case "דלתות":
                case "דלת":
                    return BuiltInCategory.OST_Doors;
                case "windows":
                case "window":
                case "חלונות":
                case "חלון":
                    return BuiltInCategory.OST_Windows;
                case "floors":
                case "floor":
                case "רצפות":
                case "רצפה":
                    return BuiltInCategory.OST_Floors;
                case "rooms":
                case "room":
                case "חדרים":
                case "חדר":
                    return BuiltInCategory.OST_Rooms;
                case "structural columns":
                case "columns":
                case "column":
                case "עמודים":
                case "עמוד":
                    return BuiltInCategory.OST_StructuralColumns;
                case "structural framing":
                case "beams":
                case "beam":
                case "קורות":
                case "קורה":
                    return BuiltInCategory.OST_StructuralFraming;
                case "ceilings":
                case "ceiling":
                case "תקרות":
                case "תקרה":
                    return BuiltInCategory.OST_Ceilings;
                case "furniture":
                case "ריהוט":
                    return BuiltInCategory.OST_Furniture;
                default:
                    return null;
            }
        }

        /// <summary>
        /// Check if wall is structural
        /// </summary>
        private bool IsStructuralWall(Wall wall)
        {
            // Check WALL_STRUCTURAL_SIGNIFICANT parameter
            Parameter structuralParam = wall.get_Parameter(BuiltInParameter.WALL_STRUCTURAL_SIGNIFICANT);
            if (structuralParam != null && structuralParam.AsInteger() == 1)
                return true;

            // Check wall function
            WallType wallType = wall.WallType;
            if (wallType != null)
            {
                Parameter functionParam = wallType.get_Parameter(BuiltInParameter.FUNCTION_PARAM);
                if (functionParam != null)
                {
                    int functionValue = functionParam.AsInteger();
                    // WallFunction.Structural = 1
                    if (functionValue == 1)
                        return true;
                }

                // Check type name for keywords
                string typeName = wallType.Name.ToLower();
                if (typeName.Contains("בטון") || typeName.Contains("concrete") ||
                    typeName.Contains("structural") || typeName.Contains("קונסטרוקטיבי"))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Get element type name
        /// </summary>
        private string GetElementTypeName(Element element)
        {
            ElementId typeId = element.GetTypeId();
            if (typeId != ElementId.InvalidElementId)
            {
                Element typeElement = _doc.GetElement(typeId);
                if (typeElement != null)
                    return typeElement.Name;
            }
            return element.Name ?? "Unknown";
        }

        /// <summary>
        /// Create a room at a specific location
        /// </summary>
        public string CreateRoom(string levelName, double x, double y, string roomName = null, string roomNumber = null)
        {
            try
            {
                // Find level from cache
                Level level = FindLevel(levelName);

                if (level == null)
                    return $"Error: Level '{levelName}' not found";

                // Convert mm to feet
                XYZ point = new XYZ(x / 304.8, y / 304.8, level.Elevation);

                using (Transaction trans = new Transaction(_doc, "Create Room"))
                {
                    trans.Start();

                    // Create room
                    Room room = _doc.Create.NewRoom(level, new UV(point.X, point.Y));

                    // Set room name if provided
                    if (!string.IsNullOrEmpty(roomName))
                    {
                        room.Name = roomName;
                    }

                    // Set room number if provided
                    if (!string.IsNullOrEmpty(roomNumber))
                    {
                        room.Number = roomNumber;
                    }

                    trans.Commit();

                    return $"✅ Room created successfully\n" +
                           $"Room ID: {room.Id.Value}\n" +
                           $"Name: {room.Name}\n" +
                           $"Number: {room.Number}\n" +
                           $"Level: {levelName}\n" +
                           $"Location: ({x}, {y}) mm";
                }
            }
            catch (Exception ex)
            {
                return $"Error creating room: {ex.Message}";
            }
        }

        /// <summary>
        /// Create a structural column at grid intersection
        /// </summary>
        public string CreateColumn(string gridX, string gridY, string baseLevelName, string topLevelName, string columnType = null)
        {
            try
            {
                // Find grids from cache
                var gridXElement = FindGrid(gridX);
                var gridYElement = FindGrid(gridY);

                if (gridXElement == null)
                    return $"Error: Grid '{gridX}' not found";
                if (gridYElement == null)
                    return $"Error: Grid '{gridY}' not found";

                // Find intersection point
                XYZ intersectionPoint = GetGridIntersection(gridXElement, gridYElement);
                if (intersectionPoint == null)
                    return $"Error: Grids '{gridX}' and '{gridY}' do not intersect";

                // Find levels from cache
                var baseLevel = FindLevel(baseLevelName);
                var topLevel = FindLevel(topLevelName);

                if (baseLevel == null)
                    return $"Error: Base level '{baseLevelName}' not found";
                if (topLevel == null)
                    return $"Error: Top level '{topLevelName}' not found";

                // Find column family symbol from cache
                FamilySymbol columnSymbol = FindColumnType(columnType);

                if (columnSymbol == null)
                    return "Error: No structural column family found in project. Please load a column family first.";

                // Set Z coordinate to base level elevation
                XYZ columnLocation = new XYZ(intersectionPoint.X, intersectionPoint.Y, baseLevel.Elevation);

                using (Transaction trans = new Transaction(_doc, "Create Column"))
                {
                    trans.Start();

                    // Activate symbol if not active
                    if (!columnSymbol.IsActive)
                        columnSymbol.Activate();

                    // Create column instance
                    FamilyInstance column = _doc.Create.NewFamilyInstance(
                        columnLocation,
                        columnSymbol,
                        baseLevel,
                        Autodesk.Revit.DB.Structure.StructuralType.Column
                    );

                    // Set top level constraint
                    Parameter topConstraint = column.get_Parameter(BuiltInParameter.FAMILY_TOP_LEVEL_PARAM);
                    if (topConstraint != null && !topConstraint.IsReadOnly)
                    {
                        topConstraint.Set(topLevel.Id);
                    }

                    trans.Commit();

                    return $"✅ Column created successfully\n" +
                           $"Column ID: {column.Id.Value}\n" +
                           $"Type: {columnSymbol.Name}\n" +
                           $"Location: Grid {gridX}/{gridY}\n" +
                           $"Base Level: {baseLevelName}\n" +
                           $"Top Level: {topLevelName}";
                }
            }
            catch (Exception ex)
            {
                return $"Error creating column: {ex.Message}";
            }
        }

        /// <summary>
        /// Create a structural beam between two grid intersections
        /// </summary>
        public string CreateBeam(string startGridX, string startGridY, string endGridX, string endGridY, string levelName, string beamType = null)
        {
            try
            {
                // Find grids from cache
                var startX = FindGrid(startGridX);
                var startY = FindGrid(startGridY);
                var endX = FindGrid(endGridX);
                var endY = FindGrid(endGridY);

                if (startX == null) return $"Error: Grid '{startGridX}' not found";
                if (startY == null) return $"Error: Grid '{startGridY}' not found";
                if (endX == null) return $"Error: Grid '{endGridX}' not found";
                if (endY == null) return $"Error: Grid '{endGridY}' not found";

                // Find intersection points
                XYZ startPoint = GetGridIntersection(startX, startY);
                XYZ endPoint = GetGridIntersection(endX, endY);

                if (startPoint == null) return $"Error: Grids '{startGridX}' and '{startGridY}' do not intersect";
                if (endPoint == null) return $"Error: Grids '{endGridX}' and '{endGridY}' do not intersect";

                // Find level from cache
                var level = FindLevel(levelName);

                if (level == null)
                    return $"Error: Level '{levelName}' not found";

                // Adjust Z coordinate to level elevation
                startPoint = new XYZ(startPoint.X, startPoint.Y, level.Elevation);
                endPoint = new XYZ(endPoint.X, endPoint.Y, level.Elevation);

                // Find beam family symbol from cache
                FamilySymbol beamSymbol = FindBeamType(beamType);

                if (beamSymbol == null)
                    return "Error: No structural framing family found in project. Please load a beam family first.";

                // Create line for beam
                Line beamLine = Line.CreateBound(startPoint, endPoint);

                using (Transaction trans = new Transaction(_doc, "Create Beam"))
                {
                    trans.Start();

                    // Activate symbol if not active
                    if (!beamSymbol.IsActive)
                        beamSymbol.Activate();

                    // Create beam instance
                    FamilyInstance beam = _doc.Create.NewFamilyInstance(
                        beamLine,
                        beamSymbol,
                        level,
                        Autodesk.Revit.DB.Structure.StructuralType.Beam
                    );

                    trans.Commit();

                    double lengthMm = beamLine.Length * 304.8;
                    return $"✅ Beam created successfully\n" +
                           $"Beam ID: {beam.Id.Value}\n" +
                           $"Type: {beamSymbol.Name}\n" +
                           $"From: Grid {startGridX}/{startGridY}\n" +
                           $"To: Grid {endGridX}/{endGridY}\n" +
                           $"Level: {levelName}\n" +
                           $"Length: {lengthMm:F0}mm";
                }
            }
            catch (Exception ex)
            {
                return $"Error creating beam: {ex.Message}";
            }
        }

        /// <summary>
        /// Create a ceiling with given boundary points
        /// </summary>
        public string CreateCeiling(string levelName, string boundaryPoints, string ceilingType = null, double heightOffset = 2700)
        {
            try
            {
                // Find level from cache
                Level level = FindLevel(levelName);

                if (level == null)
                    return $"Error: Level '{levelName}' not found";

                // Parse boundary points (format: "x1,y1;x2,y2;x3,y3" in mm)
                var points = new List<XYZ>();
                string[] pointPairs = boundaryPoints.Split(';');

                // Convert height offset to feet
                double heightFeet = heightOffset / 304.8;

                foreach (var pair in pointPairs)
                {
                    string[] coords = pair.Trim().Split(',');
                    if (coords.Length == 2)
                    {
                        if (double.TryParse(coords[0], out double x) && double.TryParse(coords[1], out double y))
                        {
                            points.Add(new XYZ(x / 304.8, y / 304.8, level.Elevation + heightFeet));
                        }
                    }
                }

                if (points.Count < 3)
                    return "Error: Need at least 3 points to create a ceiling";

                // Find ceiling type from cache
                CeilingType ceilingTypeElement = FindCeilingType(ceilingType);

                if (ceilingTypeElement == null)
                    return "Error: No ceiling type found in project";

                using (Transaction trans = new Transaction(_doc, "Create Ceiling"))
                {
                    trans.Start();

                    // Create curve loop for boundary
                    List<Curve> curves = new List<Curve>();
                    for (int i = 0; i < points.Count; i++)
                    {
                        XYZ p1 = points[i];
                        XYZ p2 = points[(i + 1) % points.Count];
                        curves.Add(Line.CreateBound(p1, p2));
                    }
                    CurveLoop curveLoop = CurveLoop.Create(curves);

                    // Create ceiling
                    Ceiling ceiling = Ceiling.Create(_doc, new List<CurveLoop> { curveLoop }, ceilingTypeElement.Id, level.Id);

                    // Set height offset parameter
                    Parameter offsetParam = ceiling.get_Parameter(BuiltInParameter.CEILING_HEIGHTABOVELEVEL_PARAM);
                    if (offsetParam != null && !offsetParam.IsReadOnly)
                    {
                        offsetParam.Set(heightFeet);
                    }

                    trans.Commit();

                    return $"✅ Ceiling created successfully\n" +
                           $"Ceiling ID: {ceiling.Id.Value}\n" +
                           $"Type: {ceilingTypeElement.Name}\n" +
                           $"Level: {levelName}\n" +
                           $"Height Offset: {heightOffset}mm\n" +
                           $"Boundary points: {points.Count}";
                }
            }
            catch (Exception ex)
            {
                return $"Error creating ceiling: {ex.Message}";
            }
        }

        /// <summary>
        /// Create a new grid line
        /// </summary>
        public string CreateGrid(string gridName, double startX, double startY, double endX, double endY)
        {
            try
            {
                // Check if grid with same name already exists (use cache)
                var existingGrid = FindGrid(gridName);

                if (existingGrid != null)
                    return $"Error: Grid '{gridName}' already exists (ID: {existingGrid.Id.Value})";

                // Convert mm to feet
                XYZ start = new XYZ(startX / 304.8, startY / 304.8, 0);
                XYZ end = new XYZ(endX / 304.8, endY / 304.8, 0);

                // Create line for grid
                Line gridLine = Line.CreateBound(start, end);

                using (Transaction trans = new Transaction(_doc, "Create Grid"))
                {
                    trans.Start();

                    // Create grid
                    Grid grid = Grid.Create(_doc, gridLine);
                    grid.Name = gridName;

                    trans.Commit();

                    double lengthMm = gridLine.Length * 304.8;
                    return $"✅ Grid created successfully\n" +
                           $"Grid Name: {gridName}\n" +
                           $"Grid ID: {grid.Id.Value}\n" +
                           $"Start: ({startX}, {startY})mm\n" +
                           $"End: ({endX}, {endY})mm\n" +
                           $"Length: {lengthMm:F0}mm";
                }
            }
            catch (Exception ex)
            {
                return $"Error creating grid: {ex.Message}";
            }
        }

        /// <summary>
        /// Create a new level at specified elevation
        /// </summary>
        public string CreateLevel(string levelName, double elevation)
        {
            try
            {
                // Check if level with same name already exists (use cache)
                var existingLevel = FindLevel(levelName);

                if (existingLevel != null)
                    return $"Error: Level '{levelName}' already exists (ID: {existingLevel.Id.Value})";

                // Convert mm to feet
                double elevationFeet = elevation / 304.8;

                using (Transaction trans = new Transaction(_doc, "Create Level"))
                {
                    trans.Start();

                    // Create level
                    Level level = Level.Create(_doc, elevationFeet);
                    level.Name = levelName;

                    trans.Commit();

                    return $"✅ Level created successfully\n" +
                           $"Level Name: {levelName}\n" +
                           $"Level ID: {level.Id.Value}\n" +
                           $"Elevation: {elevation}mm ({elevation/1000:F2}m)";
                }
            }
            catch (Exception ex)
            {
                return $"Error creating level: {ex.Message}";
            }
        }

        /// <summary>
        /// Delete elements between two grid lines
        /// </summary>
        public string DeleteElementsBetweenGrids(string gridName1, string gridName2, string categoryName, string levelName = null, bool dryRun = true)
        {
            try
            {
                // Find grids from cache
                var grid1 = FindGrid(gridName1);
                var grid2 = FindGrid(gridName2);

                if (grid1 == null) return $"Error: Grid '{gridName1}' not found";
                if (grid2 == null) return $"Error: Grid '{gridName2}' not found";

                // Get grid curves
                Curve curve1 = grid1.Curve;
                Curve curve2 = grid2.Curve;

                // Determine bounding region between grids
                BoundingBoxXYZ gridBounds = GetBoundsBetweenGrids(curve1, curve2);

                // Map category name to BuiltInCategory
                BuiltInCategory? builtInCategory = GetBuiltInCategory(categoryName);
                if (builtInCategory == null)
                    return $"Error: Unknown category '{categoryName}'";

                // Get elements in category
                FilteredElementCollector collector = new FilteredElementCollector(_doc)
                    .OfCategory(builtInCategory.Value)
                    .WhereElementIsNotElementType();

                // Apply level filter if specified (use cache)
                Level level = null;
                if (!string.IsNullOrEmpty(levelName))
                {
                    level = FindLevel(levelName);

                    if (level == null)
                        return $"Error: Level '{levelName}' not found";

                    collector = collector.WherePasses(new ElementLevelFilter(level.Id));
                }

                // Filter elements between grids
                var elementsToDelete = collector.ToList()
                    .Where(e => IsElementBetweenGrids(e, gridBounds))
                    .ToList();

                if (elementsToDelete.Count == 0)
                {
                    string filterInfo = string.IsNullOrEmpty(levelName) ? "" : $" on level '{levelName}'";
                    return $"No {categoryName} found between grids '{gridName1}' and '{gridName2}'{filterInfo}.";
                }

                // Dry run - just return count
                if (dryRun)
                {
                    string filterInfo = string.IsNullOrEmpty(levelName) ? "" : $" on level '{levelName}'";

                    var sampleElements = elementsToDelete.Take(5).Select(e =>
                        $"  - ID: {e.Id.Value}, Type: {GetElementTypeName(e)}").ToList();
                    string sampleList = string.Join("\n", sampleElements);
                    if (elementsToDelete.Count > 5)
                        sampleList += $"\n  ... and {elementsToDelete.Count - 5} more";

                    return $"🔍 DRY RUN: Found {elementsToDelete.Count} {categoryName} between grids '{gridName1}' and '{gridName2}'{filterInfo}:\n{sampleList}\n\n" +
                           $"⚠️ To actually delete these elements, set dryRun to false.";
                }

                // Actually delete elements
                using (Transaction trans = new Transaction(_doc, $"Delete {categoryName} between grids"))
                {
                    trans.Start();

                    ICollection<ElementId> idsToDelete = elementsToDelete.Select(e => e.Id).ToList();
                    int totalCount = idsToDelete.Count;

                    try
                    {
                        _doc.Delete(idsToDelete);
                        trans.Commit();

                        string filterInfo = string.IsNullOrEmpty(levelName) ? "" : $" from level '{levelName}'";
                        return $"✅ Successfully deleted {totalCount} {categoryName} between grids '{gridName1}' and '{gridName2}'{filterInfo}";
                    }
                    catch (Exception ex)
                    {
                        trans.RollBack();
                        return $"Error during batch delete: {ex.Message}";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error deleting elements between grids: {ex.Message}";
            }
        }

        /// <summary>
        /// Copy an element with an offset
        /// </summary>
        public string CopyElement(string elementIdStr, double deltaX, double deltaY, double deltaZ)
        {
            try
            {
                if (!long.TryParse(elementIdStr, out long elementIdValue))
                    return $"Error: Invalid element ID '{elementIdStr}'";

                ElementId elementId = new ElementId(elementIdValue);
                Element element = _doc.GetElement(elementId);

                if (element == null)
                    return $"Error: Element with ID {elementIdStr} not found";

                // Convert mm to feet
                XYZ translation = new XYZ(deltaX / 304.8, deltaY / 304.8, deltaZ / 304.8);

                using (Transaction trans = new Transaction(_doc, "Copy Element"))
                {
                    trans.Start();

                    ICollection<ElementId> copiedIds = ElementTransformUtils.CopyElement(
                        _doc, elementId, translation);

                    trans.Commit();

                    if (copiedIds.Count > 0)
                    {
                        ElementId newId = copiedIds.First();
                        string elementInfo = $"{element.Category?.Name ?? "Unknown"}";
                        return $"✅ Element copied successfully\n" +
                               $"Original ID: {elementIdStr}\n" +
                               $"New ID: {newId.Value}\n" +
                               $"Type: {elementInfo}\n" +
                               $"Offset: ({deltaX}, {deltaY}, {deltaZ})mm";
                    }
                    else
                    {
                        return "Error: Copy operation returned no elements";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error copying element: {ex.Message}";
            }
        }

        /// <summary>
        /// Copy an element to another level
        /// </summary>
        public string CopyElementToLevel(string elementIdStr, string targetLevelName)
        {
            try
            {
                if (!long.TryParse(elementIdStr, out long elementIdValue))
                    return $"Error: Invalid element ID '{elementIdStr}'";

                ElementId elementId = new ElementId(elementIdValue);
                Element element = _doc.GetElement(elementId);

                if (element == null)
                    return $"Error: Element with ID {elementIdStr} not found";

                // Find target level from cache
                Level targetLevel = FindLevel(targetLevelName);

                if (targetLevel == null)
                    return $"Error: Level '{targetLevelName}' not found";

                // Get source level elevation
                Level sourceLevel = null;
                Parameter levelParam = element.get_Parameter(BuiltInParameter.LEVEL_PARAM) ??
                                       element.get_Parameter(BuiltInParameter.FAMILY_LEVEL_PARAM);
                if (levelParam != null)
                {
                    sourceLevel = _doc.GetElement(levelParam.AsElementId()) as Level;
                }

                double elevationDiff = sourceLevel != null ?
                    targetLevel.Elevation - sourceLevel.Elevation : targetLevel.Elevation;

                XYZ translation = new XYZ(0, 0, elevationDiff);

                using (Transaction trans = new Transaction(_doc, "Copy Element to Level"))
                {
                    trans.Start();

                    ICollection<ElementId> copiedIds = ElementTransformUtils.CopyElement(
                        _doc, elementId, translation);

                    if (copiedIds.Count > 0)
                    {
                        ElementId newId = copiedIds.First();
                        Element newElement = _doc.GetElement(newId);

                        // Update level parameter on the copied element
                        Parameter newLevelParam = newElement.get_Parameter(BuiltInParameter.LEVEL_PARAM) ??
                                                  newElement.get_Parameter(BuiltInParameter.FAMILY_LEVEL_PARAM);
                        if (newLevelParam != null && !newLevelParam.IsReadOnly)
                        {
                            newLevelParam.Set(targetLevel.Id);
                        }

                        trans.Commit();

                        string elementInfo = $"{element.Category?.Name ?? "Unknown"}";
                        return $"✅ Element copied to level successfully\n" +
                               $"Original ID: {elementIdStr}\n" +
                               $"New ID: {newId.Value}\n" +
                               $"Type: {elementInfo}\n" +
                               $"Target Level: {targetLevelName}";
                    }
                    else
                    {
                        trans.RollBack();
                        return "Error: Copy operation returned no elements";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error copying element to level: {ex.Message}";
            }
        }

        /// <summary>
        /// Rotate an element by a specified angle
        /// </summary>
        public string RotateElement(string elementIdStr, double angle)
        {
            try
            {
                if (!long.TryParse(elementIdStr, out long elementIdValue))
                    return $"Error: Invalid element ID '{elementIdStr}'";

                ElementId elementId = new ElementId(elementIdValue);
                Element element = _doc.GetElement(elementId);

                if (element == null)
                    return $"Error: Element with ID {elementIdStr} not found";

                // Get element location for rotation axis
                Location location = element.Location;
                XYZ rotationPoint;

                if (location is LocationPoint locationPoint)
                {
                    rotationPoint = locationPoint.Point;
                }
                else if (location is LocationCurve locationCurve)
                {
                    Curve curve = locationCurve.Curve;
                    rotationPoint = (curve.GetEndPoint(0) + curve.GetEndPoint(1)) / 2;
                }
                else
                {
                    // Use bounding box center
                    BoundingBoxXYZ bbox = element.get_BoundingBox(null);
                    if (bbox != null)
                    {
                        rotationPoint = (bbox.Min + bbox.Max) / 2;
                    }
                    else
                    {
                        return "Error: Cannot determine element location for rotation";
                    }
                }

                // Create rotation axis (vertical line through rotation point)
                Line rotationAxis = Line.CreateBound(rotationPoint, rotationPoint + XYZ.BasisZ);

                // Convert degrees to radians
                double angleRadians = angle * Math.PI / 180;

                using (Transaction trans = new Transaction(_doc, "Rotate Element"))
                {
                    trans.Start();

                    ElementTransformUtils.RotateElement(_doc, elementId, rotationAxis, angleRadians);

                    trans.Commit();

                    string elementInfo = $"{element.Category?.Name ?? "Unknown"} (ID: {elementIdStr})";
                    return $"✅ Element rotated successfully\n" +
                           $"Element: {elementInfo}\n" +
                           $"Rotation: {angle}° (counter-clockwise)";
                }
            }
            catch (Exception ex)
            {
                return $"Error rotating element: {ex.Message}";
            }
        }

        /// <summary>
        /// Helper: Get intersection point of two grids
        /// </summary>
        private XYZ GetGridIntersection(Grid grid1, Grid grid2)
        {
            Curve curve1 = grid1.Curve;
            Curve curve2 = grid2.Curve;

            // Try to find intersection
            SetComparisonResult result = curve1.Intersect(curve2, out IntersectionResultArray intersections);

            if (result == SetComparisonResult.Overlap && intersections != null && intersections.Size > 0)
            {
                return intersections.get_Item(0).XYZPoint;
            }

            // If no direct intersection, extend lines and try again
            // Get endpoints of each curve
            XYZ start1 = curve1.GetEndPoint(0);
            XYZ end1 = curve1.GetEndPoint(1);
            XYZ start2 = curve2.GetEndPoint(0);
            XYZ end2 = curve2.GetEndPoint(1);

            // Direction vectors
            XYZ dir1 = (end1 - start1).Normalize();
            XYZ dir2 = (end2 - start2).Normalize();

            // Project to find closest point (2D intersection in XY plane)
            double t = ((start2.X - start1.X) * dir2.Y - (start2.Y - start1.Y) * dir2.X) /
                       (dir1.X * dir2.Y - dir1.Y * dir2.X);

            if (double.IsNaN(t) || double.IsInfinity(t))
                return null;

            XYZ intersection = start1 + t * dir1;
            return new XYZ(intersection.X, intersection.Y, 0);
        }

        /// <summary>
        /// Helper: Get bounding box between two grid curves
        /// </summary>
        private BoundingBoxXYZ GetBoundsBetweenGrids(Curve curve1, Curve curve2)
        {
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
        /// Helper: Check if element is between two grids
        /// </summary>
        private bool IsElementBetweenGrids(Element element, BoundingBoxXYZ gridBounds)
        {
            BoundingBoxXYZ elementBounds = element.get_BoundingBox(null);
            if (elementBounds == null) return false;

            XYZ elementCenter = (elementBounds.Min + elementBounds.Max) / 2;

            return elementCenter.X >= gridBounds.Min.X && elementCenter.X <= gridBounds.Max.X &&
                   elementCenter.Y >= gridBounds.Min.Y && elementCenter.Y <= gridBounds.Max.Y;
        }

        /// <summary>
        /// Parse grid intersection notation like "A1", "B-3", "C 2" into XYZ point
        /// Supports formats: "A1", "A-1", "A 1", "1A", "1-A", etc.
        /// </summary>
        private XYZ ParseGridIntersection(string point)
        {
            if (string.IsNullOrEmpty(point)) return null;

            // Remove spaces and dashes, convert to uppercase
            string cleaned = point.Replace(" ", "").Replace("-", "").ToUpper();

            // Try to split into letter part and number part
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
            Grid letterGrid = FindGrid(letterPart);
            Grid numberGrid = FindGrid(numberPart);

            // If not found, try the opposite
            if (letterGrid == null)
                letterGrid = FindGrid(numberPart);
            if (numberGrid == null)
                numberGrid = FindGrid(letterPart);

            if (letterGrid == null || numberGrid == null)
            {
                // Try to find any matching grids
                foreach (var grid in _gridsCache)
                {
                    if (letterGrid == null && grid.Name.Equals(letterPart, StringComparison.OrdinalIgnoreCase))
                        letterGrid = grid;
                    if (numberGrid == null && grid.Name.Equals(numberPart, StringComparison.OrdinalIgnoreCase))
                        numberGrid = grid;
                }
            }

            if (letterGrid == null || numberGrid == null)
                return null;

            // Get intersection point
            return GetGridIntersection(letterGrid, numberGrid);
        }
    }
}
