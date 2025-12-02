using Autodesk.Revit.DB;
using Structor.Core.Abstractions;
using Structor.Core.Helpers;
using System;

namespace Structor.Commands.Creation
{
    /// <summary>
    /// Handles wall creation operations in Revit
    /// </summary>
    public class WallCreator
    {
        private readonly Document _doc;
        private readonly IElementCache _cache;

        public WallCreator(Document doc, IElementCache cache)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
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
                    // Parse grid intersection notation (e.g., "A1" = Grid A intersects Grid 1)
                    var startIntersection = GridHelpers.ParseGridIntersectionNotation(startPoint, _cache.Grids);
                    var endIntersection = GridHelpers.ParseGridIntersectionNotation(endPoint, _cache.Grids);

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
                    var startGrid = _cache.FindGrid(gridStart);
                    var endGrid = _cache.FindGrid(gridEnd);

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
                    baseLevel = _cache.FindLevel(baseLevelName);
                    topLevel = _cache.FindLevel(topLevelName);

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
                    baseLevel = _cache.FindLevel(levelName);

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
                WallType wallTypeElement = _cache.FindWallType(wallType);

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

                    return $"Wall created successfully\n" +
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
    }
}
