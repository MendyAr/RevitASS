using Autodesk.Revit.DB;
using Structor.Core.Abstractions;
using System;

namespace Structor.Commands.Creation
{
    /// <summary>
    /// Handles door and window creation operations in Revit
    /// </summary>
    public class OpeningCreator
    {
        private readonly Document _doc;
        private readonly IElementCache _cache;

        public OpeningCreator(Document doc, IElementCache cache)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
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
                Level level = _cache.FindLevel(levelName);

                if (level == null)
                    return $"Error: Level '{levelName}' not found";

                // Find door family symbol from cache
                FamilySymbol doorSymbol = _cache.FindDoorType(doorType);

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

                    return $"Door created successfully\n" +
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
                Level level = _cache.FindLevel(levelName);

                if (level == null)
                    return $"Error: Level '{levelName}' not found";

                // Find window family symbol from cache
                FamilySymbol windowSymbol = _cache.FindWindowType(windowType);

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

                    return $"Window created successfully\n" +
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
    }
}
