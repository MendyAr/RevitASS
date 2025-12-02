using Autodesk.Revit.DB;
using Structor.Core.Abstractions;
using Structor.Core.Helpers;
using System;

namespace Structor.Commands.Creation
{
    /// <summary>
    /// Handles structural element creation (columns, beams) in Revit
    /// </summary>
    public class StructuralCreator
    {
        private readonly Document _doc;
        private readonly IElementCache _cache;

        public StructuralCreator(Document doc, IElementCache cache)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        }

        /// <summary>
        /// Create a structural column at grid intersection
        /// </summary>
        public string CreateColumn(string gridX, string gridY, string baseLevelName, string topLevelName, string columnType = null)
        {
            try
            {
                // Find grids from cache
                var gridXElement = _cache.FindGrid(gridX);
                var gridYElement = _cache.FindGrid(gridY);

                if (gridXElement == null)
                    return $"Error: Grid '{gridX}' not found";
                if (gridYElement == null)
                    return $"Error: Grid '{gridY}' not found";

                // Find intersection point
                XYZ intersectionPoint = GridHelpers.GetGridIntersection(gridXElement, gridYElement);
                if (intersectionPoint == null)
                    return $"Error: Grids '{gridX}' and '{gridY}' do not intersect";

                // Find levels from cache
                var baseLevel = _cache.FindLevel(baseLevelName);
                var topLevel = _cache.FindLevel(topLevelName);

                if (baseLevel == null)
                    return $"Error: Base level '{baseLevelName}' not found";
                if (topLevel == null)
                    return $"Error: Top level '{topLevelName}' not found";

                // Find column family symbol from cache
                FamilySymbol columnSymbol = _cache.FindColumnType(columnType);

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

                    return $"Column created successfully\n" +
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
                var startX = _cache.FindGrid(startGridX);
                var startY = _cache.FindGrid(startGridY);
                var endX = _cache.FindGrid(endGridX);
                var endY = _cache.FindGrid(endGridY);

                if (startX == null) return $"Error: Grid '{startGridX}' not found";
                if (startY == null) return $"Error: Grid '{startGridY}' not found";
                if (endX == null) return $"Error: Grid '{endGridX}' not found";
                if (endY == null) return $"Error: Grid '{endGridY}' not found";

                // Find intersection points
                XYZ startPoint = GridHelpers.GetGridIntersection(startX, startY);
                XYZ endPoint = GridHelpers.GetGridIntersection(endX, endY);

                if (startPoint == null) return $"Error: Grids '{startGridX}' and '{startGridY}' do not intersect";
                if (endPoint == null) return $"Error: Grids '{endGridX}' and '{endGridY}' do not intersect";

                // Find level from cache
                var level = _cache.FindLevel(levelName);

                if (level == null)
                    return $"Error: Level '{levelName}' not found";

                // Adjust Z coordinate to level elevation
                startPoint = new XYZ(startPoint.X, startPoint.Y, level.Elevation);
                endPoint = new XYZ(endPoint.X, endPoint.Y, level.Elevation);

                // Find beam family symbol from cache
                FamilySymbol beamSymbol = _cache.FindBeamType(beamType);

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
                    return $"Beam created successfully\n" +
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
    }
}
