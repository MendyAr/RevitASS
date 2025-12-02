using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;

namespace Structor.Queries.Elements
{
    /// <summary>
    /// Provides methods for finding elements by various criteria
    /// </summary>
    public class ElementFinder
    {
        private readonly Document _doc;

        public ElementFinder(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Finds elements between two Grid lines on a specific level
        /// </summary>
        public string FindElementsBetweenGrids(string gridName1, string gridName2, string levelName = null, string categoryName = null)
        {
            try
            {
                var grid1 = FindGridByName(gridName1);
                var grid2 = FindGridByName(gridName2);

                if (grid1 == null || grid2 == null)
                {
                    return $"Error: Could not find grids '{gridName1}' and/or '{gridName2}'";
                }

                var curve1 = grid1.Curve;
                var curve2 = grid2.Curve;

                FilteredElementCollector collector = new FilteredElementCollector(_doc);

                if (!string.IsNullOrEmpty(categoryName))
                {
                    var category = FindCategoryByName(categoryName);
                    if (category != null)
                    {
                        collector = collector.OfCategoryId(category.Id);
                    }
                }
                else
                {
                    collector = collector.WhereElementIsNotElementType();
                }

                if (!string.IsNullOrEmpty(levelName))
                {
                    var level = FindLevelByName(levelName);
                    if (level != null)
                    {
                        collector = collector.WherePasses(new ElementLevelFilter(level.Id));
                    }
                }

                var elements = collector.ToElements();
                var foundElements = new List<Element>();

                foreach (var elem in elements)
                {
                    if (IsElementBetweenGrids(elem, curve1, curve2))
                    {
                        foundElements.Add(elem);
                    }
                }

                return FormatElementsResult(foundElements, $"between grids {gridName1} and {gridName2}");
            }
            catch (Exception ex)
            {
                return $"Error searching between grids: {ex.Message}";
            }
        }

        /// <summary>
        /// Finds elements by category and optional level
        /// </summary>
        public string FindElementsByCategory(string categoryName, string levelName = null, int limit = 50)
        {
            try
            {
                var category = FindCategoryByName(categoryName);
                if (category == null)
                {
                    return $"Error: Category '{categoryName}' not found";
                }

                FilteredElementCollector collector = new FilteredElementCollector(_doc)
                    .OfCategoryId(category.Id)
                    .WhereElementIsNotElementType();

                if (!string.IsNullOrEmpty(levelName))
                {
                    var level = FindLevelByName(levelName);
                    if (level != null)
                    {
                        collector = collector.WherePasses(new ElementLevelFilter(level.Id));
                    }
                }

                var elements = collector.ToElements().Take(limit).ToList();
                return FormatElementsResult(elements, $"in category {categoryName}");
            }
            catch (Exception ex)
            {
                return $"Error searching by category: {ex.Message}";
            }
        }

        /// <summary>
        /// Finds elements by level name
        /// </summary>
        public string FindElementsByLevel(string levelName, string categoryName = null, int limit = 50)
        {
            try
            {
                var level = FindLevelByName(levelName);
                if (level == null)
                {
                    return $"Error: Level '{levelName}' not found";
                }

                FilteredElementCollector collector = new FilteredElementCollector(_doc)
                    .WherePasses(new ElementLevelFilter(level.Id));

                if (!string.IsNullOrEmpty(categoryName))
                {
                    var category = FindCategoryByName(categoryName);
                    if (category != null)
                    {
                        collector = collector.OfCategoryId(category.Id);
                    }
                }

                collector = collector.WhereElementIsNotElementType();

                var elements = collector.ToElements().Take(limit).ToList();
                return FormatElementsResult(elements, $"on level {levelName}");
            }
            catch (Exception ex)
            {
                return $"Error searching by level: {ex.Message}";
            }
        }

        #region Helper Methods

        public Grid FindGridByName(string gridName)
        {
            return new FilteredElementCollector(_doc)
                .OfClass(typeof(Grid))
                .Cast<Grid>()
                .FirstOrDefault(g => g.Name.Equals(gridName, StringComparison.OrdinalIgnoreCase));
        }

        public Level FindLevelByName(string levelName)
        {
            return new FilteredElementCollector(_doc)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .FirstOrDefault(l => l.Name.Equals(levelName, StringComparison.OrdinalIgnoreCase));
        }

        public Category FindCategoryByName(string categoryName)
        {
            var categories = _doc.Settings.Categories;
            foreach (Category cat in categories)
            {
                if (cat.Name.Equals(categoryName, StringComparison.OrdinalIgnoreCase))
                {
                    return cat;
                }
            }
            return null;
        }

        public string GetAvailableLevelNames()
        {
            try
            {
                var levels = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Level))
                    .Cast<Level>()
                    .OrderBy(l => l.Elevation)
                    .Select(l => l.Name);

                return string.Join(", ", levels);
            }
            catch
            {
                return "Unable to get levels";
            }
        }

        private bool IsElementBetweenGrids(Element element, Curve grid1Curve, Curve grid2Curve)
        {
            try
            {
                XYZ point = null;

                if (element.Location is LocationPoint lp)
                {
                    point = lp.Point;
                }
                else if (element.Location is LocationCurve lc)
                {
                    point = (lc.Curve.GetEndPoint(0) + lc.Curve.GetEndPoint(1)) / 2;
                }
                else
                {
                    var bbox = element.get_BoundingBox(null);
                    if (bbox != null)
                    {
                        point = (bbox.Min + bbox.Max) / 2;
                    }
                }

                if (point == null)
                    return false;

                var param1 = grid1Curve.Project(point);
                var param2 = grid2Curve.Project(point);

                if (param1 == null || param2 == null)
                    return false;

                var projectedPoint1 = param1.XYZPoint;
                var projectedPoint2 = param2.XYZPoint;

                double dist1 = point.DistanceTo(projectedPoint1);
                double dist2 = point.DistanceTo(projectedPoint2);
                double gridDistance = projectedPoint1.DistanceTo(projectedPoint2);

                const double tolerance = 5.0;
                return (dist1 + dist2) <= (gridDistance + tolerance);
            }
            catch
            {
                return false;
            }
        }

        public string FormatElementsResult(List<Element> elements, string context)
        {
            if (elements.Count == 0)
            {
                return $"No elements found {context}.";
            }

            var result = new StringBuilder();
            result.AppendLine($"Found {elements.Count} element(s) {context}:");
            result.AppendLine();

            foreach (var elem in elements.Take(20))
            {
                result.AppendLine($"• {elem.Name ?? "Unnamed"} (ID: {elem.Id.Value})");
                result.AppendLine($"  Category: {elem.Category?.Name ?? "N/A"}");
                result.AppendLine($"  Type: {elem.GetType().Name}");

                if (elem is FamilyInstance fi && fi.Symbol != null)
                {
                    result.AppendLine($"  Family: {fi.Symbol.FamilyName}");
                }

                var levelId = elem.LevelId;
                if (levelId != null && levelId != ElementId.InvalidElementId)
                {
                    var level = _doc.GetElement(levelId) as Level;
                    result.AppendLine($"  Level: {level?.Name ?? "N/A"}");
                }

                result.AppendLine();
            }

            if (elements.Count > 20)
            {
                result.AppendLine($"... and {elements.Count - 20} more elements");
            }

            return result.ToString();
        }

        #endregion
    }
}
