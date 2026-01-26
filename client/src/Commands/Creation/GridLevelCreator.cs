using Autodesk.Revit.DB;
using Structor.Core.Abstractions;
using System;

namespace Structor.Commands.Creation
{
    /// <summary>
    /// Handles grid and level creation operations in Revit
    /// </summary>
    public class GridLevelCreator
    {
        private readonly Document _doc;
        private readonly IElementCache _cache;

        public GridLevelCreator(Document doc, IElementCache cache)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        }

        /// <summary>
        /// Create a new grid line
        /// </summary>
        public string CreateGrid(string gridName, double startX, double startY, double endX, double endY)
        {
            try
            {
                // Check if grid with same name already exists (use cache)
                var existingGrid = _cache.FindGrid(gridName);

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

                    // Invalidate cache so new grid is available immediately
                    _cache.Invalidate();

                    double lengthMm = gridLine.Length * 304.8;
                    return $"Grid created successfully\n" +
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
                var existingLevel = _cache.FindLevel(levelName);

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

                    // Invalidate cache so new level is available immediately
                    _cache.Invalidate();

                    return $"Level created successfully\n" +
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
    }
}
