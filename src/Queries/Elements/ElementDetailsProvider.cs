using System;
using System.Text;
using Autodesk.Revit.DB;

namespace Structor.Queries.Elements
{
    /// <summary>
    /// Provides detailed information about specific elements
    /// </summary>
    public class ElementDetailsProvider
    {
        private readonly Document _doc;

        public ElementDetailsProvider(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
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

                var element = _doc.GetElement(new ElementId(id));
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
        /// Formats detailed information for a single element
        /// </summary>
        public string FormatSingleElementDetails(Element element)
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
                var level = _doc.GetElement(levelId) as Level;
                result.AppendLine($"Level: {level?.Name ?? "N/A"}");
            }

            result.AppendLine();
            result.AppendLine("Parameters:");
            AppendKeyParameters(element, result);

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

        /// <summary>
        /// Gets the type name for an element
        /// </summary>
        public string GetElementTypeName(Element element)
        {
            try
            {
                var typeId = element.GetTypeId();
                if (typeId != null && typeId != ElementId.InvalidElementId)
                {
                    var typeElem = _doc.GetElement(typeId);
                    if (typeElem != null)
                        return typeElem.Name;
                }

                if (element is FamilyInstance fi && fi.Symbol != null)
                {
                    return fi.Symbol.Name;
                }

                return element.Name ?? "Unknown";
            }
            catch
            {
                return "Unknown";
            }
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
    }
}
