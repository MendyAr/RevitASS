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

                // Get source level elevation based on element type
                Level sourceLevel = GetElementLevel(element);

                double elevationDiff = sourceLevel != null ?
                    targetLevel.Elevation - sourceLevel.Elevation : targetLevel.Elevation;

                // Translate all elements by the elevation difference
                XYZ translation = new XYZ(0, 0, elevationDiff);

                using (Transaction trans = new Transaction(_doc, "Copy Element to Level"))
                {
                    trans.Start();

                    ICollection<ElementId> copiedIds = ElementTransformUtils.CopyElement(
                        _doc, elementId, translation);

                    if (copiedIds.Count > 0)
                    {
                        ElementId newId = copiedIds.First();

                        // CRITICAL: Regenerate document BEFORE accessing/modifying the new element
                        // Without this, the element's parameters may not be fully initialized,
                        // causing SetElementLevel to fail silently and the element to be deleted on commit
                        _doc.Regenerate();

                        Element newElement = _doc.GetElement(newId);

                        if (newElement == null)
                        {
                            trans.RollBack();
                            return $"Error: Copied element {newId.Value} could not be retrieved after regeneration";
                        }

                        // Update level based on element type
                        bool levelSet = SetElementLevel(newElement, targetLevel);

                        if (!levelSet)
                        {
                            // Element was copied but couldn't set level - this is okay for some element types
                            // The element is still valid, just at the translated position
                            System.Diagnostics.Debug.WriteLine($"Warning: Could not set level parameter for element {newId.Value}");
                        }

                        // Commit and verify success
                        TransactionStatus status = trans.Commit();

                        if (status != TransactionStatus.Committed)
                        {
                            return $"Error: Transaction failed with status {status}";
                        }

                        // Verify element still exists after commit
                        Element verifyElement = _doc.GetElement(newId);
                        if (verifyElement == null)
                        {
                            return $"Error: Element was created but deleted during commit (constraint violation)";
                        }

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

        /// <summary>
        /// Gets the level associated with an element based on its type.
        /// Different element types use different parameters for level association.
        /// </summary>
        private Level GetElementLevel(Element element)
        {
            Parameter levelParam = null;

            // Walls use WALL_BASE_CONSTRAINT
            if (element is Wall)
            {
                levelParam = element.get_Parameter(BuiltInParameter.WALL_BASE_CONSTRAINT);
            }
            // Floors use LEVEL_PARAM
            else if (element is Floor)
            {
                levelParam = element.get_Parameter(BuiltInParameter.LEVEL_PARAM);
            }
            // Family instances (doors, windows, furniture)
            else if (element is FamilyInstance)
            {
                levelParam = element.get_Parameter(BuiltInParameter.FAMILY_LEVEL_PARAM) ??
                             element.get_Parameter(BuiltInParameter.LEVEL_PARAM);
            }
            // Generic fallback
            else
            {
                levelParam = element.get_Parameter(BuiltInParameter.LEVEL_PARAM) ??
                             element.get_Parameter(BuiltInParameter.FAMILY_LEVEL_PARAM);
            }

            if (levelParam != null && levelParam.HasValue)
            {
                return _doc.GetElement(levelParam.AsElementId()) as Level;
            }

            return null;
        }

        /// <summary>
        /// Sets the level on an element based on its type.
        /// Different element types use different parameters for level association.
        /// </summary>
        /// <returns>True if level was set successfully, false otherwise</returns>
        private bool SetElementLevel(Element element, Level targetLevel)
        {
            if (element == null || targetLevel == null) return false;

            // Walls use WALL_BASE_CONSTRAINT
            if (element is Wall wall)
            {
                Parameter levelParam = wall.get_Parameter(BuiltInParameter.WALL_BASE_CONSTRAINT);
                if (levelParam != null && !levelParam.IsReadOnly)
                {
                    return levelParam.Set(targetLevel.Id);
                }
            }
            // Floors: Level is typically read-only (sketch-based)
            // The Z translation already positions the floor correctly at target elevation
            // DON'T modify HeightOffset - that would double-move the floor
            else if (element is Floor)
            {
                // Floor geometry was already moved by the Z translation in CopyElementToLevel
                // The floor will be associated with the original level but positioned correctly
                // This is the expected behavior for sketch-based elements
                return true;
            }
            // Family instances (doors, windows, furniture)
            else if (element is FamilyInstance fi)
            {
                Parameter levelParam = fi.get_Parameter(BuiltInParameter.FAMILY_LEVEL_PARAM) ??
                             fi.get_Parameter(BuiltInParameter.LEVEL_PARAM);
                if (levelParam != null && !levelParam.IsReadOnly)
                {
                    return levelParam.Set(targetLevel.Id);
                }
            }
            // Generic fallback
            else
            {
                Parameter levelParam = element.get_Parameter(BuiltInParameter.LEVEL_PARAM) ??
                             element.get_Parameter(BuiltInParameter.FAMILY_LEVEL_PARAM);
                if (levelParam != null && !levelParam.IsReadOnly)
                {
                    return levelParam.Set(targetLevel.Id);
                }
            }

            return false;
        }
    }
}
