using Autodesk.Revit.DB;
using Structor.Core.Abstractions;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Structor.Commands.Modification
{
    /// <summary>
    /// Handles element copy operations in Revit
    /// </summary>
    public class ElementCopier
    {
        private readonly Document _doc;
        private readonly IElementCache _cache;

        public ElementCopier(Document doc, IElementCache cache)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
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
                        return $"Element copied successfully\n" +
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
                Level targetLevel = _cache.FindLevel(targetLevelName);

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
                        return $"Element copied to level successfully\n" +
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
    }
}
