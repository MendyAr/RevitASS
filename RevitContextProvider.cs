using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace RevitGeminiChat
{
    /// <summary>
    /// Provides context information about the current Revit project
    /// </summary>
    public class RevitContextProvider
    {
        private readonly Document _document;
        private readonly UIDocument _uidoc;

        public RevitContextProvider(Document document, UIDocument uidoc = null)
        {
            _document = document ?? throw new ArgumentNullException(nameof(document));
            _uidoc = uidoc;
        }

        /// <summary>
        /// Gets detailed information about currently selected elements
        /// </summary>
        public string GetSelectedElementsContext()
        {
            if (_uidoc == null)
                return "";

            var selection = _uidoc.Selection;
            var selectedIds = selection.GetElementIds();

            if (selectedIds.Count == 0)
                return "";

            var context = new StringBuilder();
            context.AppendLine();
            context.AppendLine("=== SELECTED ELEMENTS ===");
            context.AppendLine($"Number of selected elements: {selectedIds.Count}");
            context.AppendLine();

            foreach (var id in selectedIds.Take(10)) // Limit to 10 elements
            {
                var element = _document.GetElement(id);
                if (element != null)
                {
                    context.AppendLine($"ELEMENT: {element.Name ?? "Unnamed"}");
                    context.AppendLine($"- ID: {id.Value}");
                    context.AppendLine($"- Category: {element.Category?.Name ?? "N/A"}");
                    context.AppendLine($"- Type: {element.GetType().Name}");

                    // Get element type if available
                    if (element is FamilyInstance fi && fi.Symbol != null)
                    {
                        context.AppendLine($"- Family: {fi.Symbol.FamilyName}");
                        context.AppendLine($"- Type Name: {fi.Symbol.Name}");
                    }

                    // Get level
                    var levelId = element.LevelId;
                    if (levelId != null && levelId != ElementId.InvalidElementId)
                    {
                        var level = _document.GetElement(levelId) as Level;
                        context.AppendLine($"- Level: {level?.Name ?? "N/A"}");
                    }

                    // Get key parameters
                    context.AppendLine("- Key Parameters:");
                    GetKeyParameters(element, context);

                    // Get location info
                    if (element.Location is LocationPoint lp)
                    {
                        var pt = lp.Point;
                        context.AppendLine($"- Location: ({pt.X:F2}, {pt.Y:F2}, {pt.Z:F2})");
                    }
                    else if (element.Location is LocationCurve lc)
                    {
                        var curve = lc.Curve;
                        context.AppendLine($"- Length: {curve.Length:F2} ft");
                    }

                    context.AppendLine();
                }
            }

            if (selectedIds.Count > 10)
            {
                context.AppendLine($"... and {selectedIds.Count - 10} more elements");
            }

            context.AppendLine("=== END SELECTED ELEMENTS ===");
            context.AppendLine();

            return context.ToString();
        }

        private void GetKeyParameters(Element element, StringBuilder context)
        {
            var importantParams = new[]
            {
                "Mark", "Comments", "Type Mark", "Width", "Height", "Length",
                "Structural Material", "Volume", "Area", "Thickness",
                "Top Constraint", "Base Constraint", "Top Offset", "Base Offset"
            };

            foreach (var paramName in importantParams)
            {
                var param = element.LookupParameter(paramName);
                if (param != null && param.HasValue)
                {
                    string value = GetParameterValue(param);
                    if (!string.IsNullOrEmpty(value))
                    {
                        context.AppendLine($"  • {paramName}: {value}");
                    }
                }
            }
        }

        private string GetParameterValue(Parameter param)
        {
            switch (param.StorageType)
            {
                case StorageType.Double:
                    return $"{param.AsDouble():F2}";
                case StorageType.Integer:
                    return param.AsInteger().ToString();
                case StorageType.String:
                    return param.AsString();
                case StorageType.ElementId:
                    var elemId = param.AsElementId();
                    if (elemId != null && elemId != ElementId.InvalidElementId)
                    {
                        var elem = _document.GetElement(elemId);
                        return elem?.Name ?? elemId.ToString();
                    }
                    return "";
                default:
                    return "";
            }
        }

        /// <summary>
        /// Generates a comprehensive context string about the current project
        /// </summary>
        public string GetProjectContext()
        {
            var context = new StringBuilder();

            context.AppendLine("=== REVIT PROJECT CONTEXT ===");
            context.AppendLine();

            // Basic project info
            context.AppendLine("PROJECT INFORMATION:");
            context.AppendLine($"- Project Name: {_document.Title}");
            context.AppendLine($"- Is Family: {_document.IsFamilyDocument}");
            context.AppendLine($"- Is Workshared: {_document.IsWorkshared}");
            context.AppendLine();

            // Element statistics
            context.AppendLine("ELEMENT COUNTS:");
            var elementCounts = GetElementCounts();
            foreach (var kvp in elementCounts.OrderByDescending(x => x.Value))
            {
                context.AppendLine($"- {kvp.Key}: {kvp.Value}");
            }
            context.AppendLine();

            // Levels
            context.AppendLine("LEVELS:");
            var levels = GetLevels();
            foreach (var level in levels)
            {
                context.AppendLine($"- {level.Name} (Elevation: {level.Elevation:F2} ft)");
            }
            context.AppendLine();

            // Views
            context.AppendLine("VIEWS:");
            var viewCounts = GetViewCounts();
            foreach (var kvp in viewCounts)
            {
                context.AppendLine($"- {kvp.Key}: {kvp.Value}");
            }
            context.AppendLine();

            context.AppendLine("=== END CONTEXT ===");
            context.AppendLine();

            return context.ToString();
        }

        /// <summary>
        /// Gets count of elements by category
        /// </summary>
        private Dictionary<string, int> GetElementCounts()
        {
            var counts = new Dictionary<string, int>();

            try
            {
                // Common categories to count
                var categoriesToCount = new[]
                {
                    BuiltInCategory.OST_Walls,
                    BuiltInCategory.OST_Floors,
                    BuiltInCategory.OST_Roofs,
                    BuiltInCategory.OST_Doors,
                    BuiltInCategory.OST_Windows,
                    BuiltInCategory.OST_StructuralColumns,
                    BuiltInCategory.OST_StructuralFraming,
                    BuiltInCategory.OST_Rooms,
                    BuiltInCategory.OST_Stairs,
                    BuiltInCategory.OST_MEPSpaces
                };

                foreach (var builtInCat in categoriesToCount)
                {
                    try
                    {
                        var category = Category.GetCategory(_document, builtInCat);
                        if (category != null)
                        {
                            var collector = new FilteredElementCollector(_document)
                                .OfCategoryId(category.Id)
                                .WhereElementIsNotElementType();

                            int count = collector.GetElementCount();
                            if (count > 0)
                            {
                                counts[category.Name] = count;
                            }
                        }
                    }
                    catch
                    {
                        // Category might not exist in this project
                    }
                }
            }
            catch (Exception ex)
            {
                counts["Error"] = 0;
            }

            return counts;
        }

        /// <summary>
        /// Gets list of levels in the project
        /// </summary>
        private List<LevelInfo> GetLevels()
        {
            var levels = new List<LevelInfo>();

            try
            {
                var collector = new FilteredElementCollector(_document)
                    .OfClass(typeof(Level))
                    .Cast<Level>()
                    .OrderBy(l => l.Elevation);

                foreach (var level in collector)
                {
                    levels.Add(new LevelInfo
                    {
                        Name = level.Name,
                        Elevation = level.Elevation
                    });
                }
            }
            catch (Exception ex)
            {
                // Handle error
            }

            return levels;
        }

        /// <summary>
        /// Gets count of views by type
        /// </summary>
        private Dictionary<string, int> GetViewCounts()
        {
            var counts = new Dictionary<string, int>();

            try
            {
                var views = new FilteredElementCollector(_document)
                    .OfClass(typeof(View))
                    .Cast<View>()
                    .Where(v => !v.IsTemplate)
                    .GroupBy(v => v.ViewType.ToString());

                foreach (var group in views)
                {
                    counts[group.Key] = group.Count();
                }
            }
            catch (Exception ex)
            {
                // Handle error
            }

            return counts;
        }

        private class LevelInfo
        {
            public string Name { get; set; }
            public double Elevation { get; set; }
        }

        // ===== FUNCTION CALLING QUERY METHODS =====

        /// <summary>
        /// Finds elements between two Grid lines on a specific level
        /// </summary>
        public string FindElementsBetweenGrids(string gridName1, string gridName2, string levelName = null, string categoryName = null)
        {
            try
            {
                // Find the two grids
                var grid1 = FindGridByName(gridName1);
                var grid2 = FindGridByName(gridName2);

                if (grid1 == null || grid2 == null)
                {
                    return $"Error: Could not find grids '{gridName1}' and/or '{gridName2}'";
                }

                // Get grid curves
                var curve1 = grid1.Curve;
                var curve2 = grid2.Curve;

                // Start building collector
                FilteredElementCollector collector = new FilteredElementCollector(_document);

                // Filter by category if specified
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
                    // Default to common structural/architectural categories
                    collector = collector.WhereElementIsNotElementType();
                }

                // Filter by level if specified
                if (!string.IsNullOrEmpty(levelName))
                {
                    var level = FindLevelByName(levelName);
                    if (level != null)
                    {
                        collector = collector.WherePasses(new ElementLevelFilter(level.Id));
                    }
                }

                // Get all elements and filter by location
                var elements = collector.ToElements();
                var foundElements = new List<Element>();

                foreach (var elem in elements)
                {
                    if (IsElementBetweenGrids(elem, curve1, curve2))
                    {
                        foundElements.Add(elem);
                    }
                }

                // Build result string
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

                FilteredElementCollector collector = new FilteredElementCollector(_document)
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

                FilteredElementCollector collector = new FilteredElementCollector(_document)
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

        /// <summary>
        /// Gets detailed information about a specific element by ID
        /// </summary>
        public string GetElementDetails(string elementId)
        {
            try
            {
                if (!long.TryParse(elementId, out long id))
                {
                    return "Error: Invalid element ID format";
                }

                var element = _document.GetElement(new ElementId(id));
                if (element == null)
                {
                    return $"Error: Element with ID {elementId} not found";
                }

                return FormatSingleElementDetails(element);
            }
            catch (Exception ex)
            {
                return $"Error getting element details: {ex.Message}";
            }
        }

        /// <summary>
        /// Lists all available grids in the project
        /// </summary>
        public string ListAllGrids()
        {
            try
            {
                var grids = new FilteredElementCollector(_document)
                    .OfClass(typeof(Grid))
                    .Cast<Grid>()
                    .OrderBy(g => g.Name)
                    .ToList();

                if (grids.Count == 0)
                {
                    return "No grids found in the project.";
                }

                var result = new StringBuilder();
                result.AppendLine($"Found {grids.Count} grids:");
                foreach (var grid in grids)
                {
                    result.AppendLine($"- {grid.Name} (ID: {grid.Id.Value})");
                }
                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error listing grids: {ex.Message}";
            }
        }

        // ===== HELPER METHODS =====

        private Grid FindGridByName(string gridName)
        {
            return new FilteredElementCollector(_document)
                .OfClass(typeof(Grid))
                .Cast<Grid>()
                .FirstOrDefault(g => g.Name.Equals(gridName, StringComparison.OrdinalIgnoreCase));
        }

        private Level FindLevelByName(string levelName)
        {
            return new FilteredElementCollector(_document)
                .OfClass(typeof(Level))
                .Cast<Level>()
                .FirstOrDefault(l => l.Name.Equals(levelName, StringComparison.OrdinalIgnoreCase));
        }

        private Category FindCategoryByName(string categoryName)
        {
            // Try to find category by name
            var categories = _document.Settings.Categories;
            foreach (Category cat in categories)
            {
                if (cat.Name.Equals(categoryName, StringComparison.OrdinalIgnoreCase))
                {
                    return cat;
                }
            }
            return null;
        }

        private bool IsElementBetweenGrids(Element element, Curve grid1Curve, Curve grid2Curve)
        {
            try
            {
                // Get element location
                XYZ point = null;

                if (element.Location is LocationPoint lp)
                {
                    point = lp.Point;
                }
                else if (element.Location is LocationCurve lc)
                {
                    // Use midpoint of curve
                    point = (lc.Curve.GetEndPoint(0) + lc.Curve.GetEndPoint(1)) / 2;
                }
                else
                {
                    // Try to get bounding box center
                    var bbox = element.get_BoundingBox(null);
                    if (bbox != null)
                    {
                        point = (bbox.Min + bbox.Max) / 2;
                    }
                }

                if (point == null)
                    return false;

                // Project point onto both grid lines
                var param1 = grid1Curve.Project(point);
                var param2 = grid2Curve.Project(point);

                if (param1 == null || param2 == null)
                    return false;

                var projectedPoint1 = param1.XYZPoint;
                var projectedPoint2 = param2.XYZPoint;

                // Calculate distances
                double dist1 = point.DistanceTo(projectedPoint1);
                double dist2 = point.DistanceTo(projectedPoint2);
                double gridDistance = projectedPoint1.DistanceTo(projectedPoint2);

                // Element is "between" if it's reasonably close to both grids
                // and the sum of distances is approximately equal to grid distance
                const double tolerance = 5.0; // 5 feet tolerance
                return (dist1 + dist2) <= (gridDistance + tolerance);
            }
            catch
            {
                return false;
            }
        }

        private string FormatElementsResult(List<Element> elements, string context)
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
                    var level = _document.GetElement(levelId) as Level;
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

        private string FormatSingleElementDetails(Element element)
        {
            var result = new StringBuilder();
            result.AppendLine($"=== ELEMENT DETAILS ===");
            result.AppendLine($"Name: {element.Name ?? "Unnamed"}");
            result.AppendLine($"ID: {element.Id.Value}");
            result.AppendLine($"Category: {element.Category?.Name ?? "N/A"}");
            result.AppendLine($"Type: {element.GetType().Name}");
            result.AppendLine();

            if (element is FamilyInstance fi && fi.Symbol != null)
            {
                result.AppendLine($"Family: {fi.Symbol.FamilyName}");
                result.AppendLine($"Type Name: {fi.Symbol.Name}");
                result.AppendLine();
            }

            var levelId = element.LevelId;
            if (levelId != null && levelId != ElementId.InvalidElementId)
            {
                var level = _document.GetElement(levelId) as Level;
                result.AppendLine($"Level: {level?.Name ?? "N/A"}");
            }

            result.AppendLine();
            result.AppendLine("Parameters:");
            GetKeyParameters(element, result);

            if (element.Location is LocationPoint lp)
            {
                var pt = lp.Point;
                result.AppendLine();
                result.AppendLine($"Location: ({pt.X:F2}, {pt.Y:F2}, {pt.Z:F2})");
            }
            else if (element.Location is LocationCurve lc)
            {
                var curve = lc.Curve;
                result.AppendLine();
                result.AppendLine($"Length: {curve.Length:F2} ft");
                result.AppendLine($"Start: ({curve.GetEndPoint(0).X:F2}, {curve.GetEndPoint(0).Y:F2}, {curve.GetEndPoint(0).Z:F2})");
                result.AppendLine($"End: ({curve.GetEndPoint(1).X:F2}, {curve.GetEndPoint(1).Y:F2}, {curve.GetEndPoint(1).Z:F2})");
            }

            return result.ToString();
        }
    }
}
