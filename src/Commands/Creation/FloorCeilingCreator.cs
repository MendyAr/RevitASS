using Autodesk.Revit.DB;
using Structor.Core.Abstractions;
using System;
using System.Collections.Generic;

namespace Structor.Commands.Creation
{
    /// <summary>
    /// Handles floor and ceiling creation operations in Revit
    /// </summary>
    public class FloorCeilingCreator
    {
        private readonly Document _doc;
        private readonly IElementCache _cache;

        public FloorCeilingCreator(Document doc, IElementCache cache)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        }

        /// <summary>
        /// Create a floor by level and boundary points
        /// </summary>
        public string CreateFloor(string levelName, string boundaryPoints, string floorType = null)
        {
            try
            {
                // Find level from cache
                Level level = _cache.FindLevel(levelName);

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
                FloorType floorTypeElement = _cache.FindFloorType(floorType);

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

                    return $"Floor created successfully\n" +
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
        /// Create a ceiling with given boundary points
        /// </summary>
        public string CreateCeiling(string levelName, string boundaryPoints, string ceilingType = null, double heightOffset = 2700)
        {
            try
            {
                // Find level from cache
                Level level = _cache.FindLevel(levelName);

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
                CeilingType ceilingTypeElement = _cache.FindCeilingType(ceilingType);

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

                    return $"Ceiling created successfully\n" +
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
    }
}
