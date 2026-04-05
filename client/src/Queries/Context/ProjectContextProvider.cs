using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Structor.Core;

namespace Structor.Queries.Context
{
    /// <summary>
    /// Provides context information about the current Revit project and selected elements
    /// </summary>
    public class ProjectContextProvider
    {
        private readonly Document _doc;
        private readonly UIDocument _uidoc;

        public ProjectContextProvider(Document doc, UIDocument uidoc = null)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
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

            foreach (var id in selectedIds.Take(10))
            {
                var element = _doc.GetElement(id);
                if (element != null)
                {
                    context.AppendLine($"ELEMENT: {element.Name ?? "Unnamed"}");
                    context.AppendLine($"- ID: {id.Value}");
                    context.AppendLine($"- Category: {element.Category?.Name ?? "N/A"}");
                    context.AppendLine($"- Type: {element.GetType().Name}");

                    if (element is FamilyInstance fi && fi.Symbol != null)
                    {
                        context.AppendLine($"- Family: {fi.Symbol.FamilyName}");
                        context.AppendLine($"- Type Name: {fi.Symbol.Name}");
                    }

                    var levelId = element.LevelId;
                    if (levelId != null && levelId != ElementId.InvalidElementId)
                    {
                        var level = _doc.GetElement(levelId) as Level;
                        context.AppendLine($"- Level: {level?.Name ?? "N/A"}");
                    }

                    context.AppendLine("- Key Parameters:");
                    AppendKeyParameters(element, context);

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

        /// <summary>
        /// Gets the current element mass counts across all major categories
        /// </summary>
        public string GetElementMassCountsContext()
        {
            var countContext = new StringBuilder();
            countContext.AppendLine("ELEMENT COUNTS:");
            var elementCounts = GetElementCounts();
            
            bool hasElements = false;
            foreach (var kvp in elementCounts.OrderByDescending(x => x.Value))
            {
                if (kvp.Value > 0)
                {
                    countContext.AppendLine($"- {kvp.Key}: {kvp.Value}");
                    hasElements = true;
                }
            }
            
            return hasElements ? countContext.ToString() : "ELEMENT COUNTS: 0 (Empty Project)";
        }

        /// <summary>
        /// Gets basic info about the user's currently focused view tab
        /// </summary>
        public string GetActiveViewContext()
        {
            if (_uidoc == null || _uidoc.ActiveView == null) return "";
            var view = _uidoc.ActiveView;
            return $"ACTIVE VIEW: {view.Name} (ID: {view.Id.Value}, Type: {view.ViewType})";
        }

        /// <summary>
        /// Generates a comprehensive context string about the current project
        /// </summary>
        public string GetProjectContext()
        {
            var context = new StringBuilder();

            context.AppendLine("=== REVIT PROJECT CONTEXT ===");
            context.AppendLine();

            context.AppendLine("PROJECT INFORMATION:");
            context.AppendLine($"- Project Name: {_doc.Title}");
            context.AppendLine($"- Is Family: {_doc.IsFamilyDocument}");
            context.AppendLine($"- Is Workshared: {_doc.IsWorkshared}");
            context.AppendLine();



            context.AppendLine("LEVELS:");
            var levels = GetLevelsList();
            foreach (var level in levels)
            {
                context.AppendLine($"- {level.Name} (Elevation: {level.Elevation:F2} ft)");
            }
            context.AppendLine();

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

        private void AppendKeyParameters(Element element, StringBuilder context)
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
                        var elem = _doc.GetElement(elemId);
                        return elem?.Name ?? elemId.ToString();
                    }
                    return "";
                default:
                    return "";
            }
        }

        private Dictionary<string, int> GetElementCounts()
        {
            var counts = new Dictionary<string, int>();

            try
            {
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
                        var category = Category.GetCategory(_doc, builtInCat);
                        if (category != null)
                        {
                            var collector = new FilteredElementCollector(_doc)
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
                        // Category might not exist
                    }
                }
            }
            catch
            {
                counts["Error"] = 0;
            }

            return counts;
        }

        private List<LevelData> GetLevelsList()
        {
            var levels = new List<LevelData>();

            try
            {
                var collector = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Level))
                    .Cast<Level>()
                    .OrderBy(l => l.Elevation);

                foreach (var level in collector)
                {
                    levels.Add(new LevelData
                    {
                        Name = level.Name,
                        Elevation = level.Elevation
                    });
                }
            }
            catch
            {
                // Handle error
            }

            return levels;
        }

        private Dictionary<string, int> GetViewCounts()
        {
            var counts = new Dictionary<string, int>();

            try
            {
                var views = new FilteredElementCollector(_doc)
                    .OfClass(typeof(View))
                    .Cast<View>()
                    .Where(v => !v.IsTemplate)
                    .GroupBy(v => v.ViewType.ToString());

                foreach (var group in views)
                {
                    counts[group.Key] = group.Count();
                }
            }
            catch
            {
                // Handle error
            }

            return counts;
        }

        private class LevelData
        {
            public string Name { get; set; }
            public double Elevation { get; set; }
        }
    }
}
