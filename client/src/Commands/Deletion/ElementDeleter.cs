using Autodesk.Revit.DB;
using Structor.Core.Abstractions;
using Structor.Core.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Structor.Commands.Deletion
{
    /// <summary>
    /// Handles element deletion operations in Revit
    /// </summary>
    public class ElementDeleter
    {
        private readonly Document _doc;
        private readonly IElementCache _cache;

        public ElementDeleter(Document doc, IElementCache cache)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        }

        /// <summary>
        /// Delete an element
        /// </summary>
        public string DeleteElement(string elementIdStr)
        {
            try
            {
                if (!long.TryParse(elementIdStr, out long elementIdValue))
                    return $"Error: Invalid element ID '{elementIdStr}'";

                ElementId elementId = new ElementId(elementIdValue);
                Element element = _doc.GetElement(elementId);

                if (element == null)
                    return $"Error: Element with ID {elementIdStr} not found";

                string elementInfo = $"{element.Category?.Name ?? "Unknown"} (ID: {elementIdStr})";

                using (Transaction trans = new Transaction(_doc, "Delete Element"))
                {
                    trans.Start();

                    _doc.Delete(elementId);

                    trans.Commit();

                    return $"Element deleted successfully: {elementInfo}";
                }
            }
            catch (Exception ex)
            {
                return $"Error deleting element: {ex.Message}";
            }
        }

        /// <summary>
        /// Delete multiple elements by filter criteria
        /// </summary>
        public string DeleteElementsByFilter(string categoryName, string levelName = null, string wallFunction = null, bool dryRun = true)
        {
            try
            {
                // Map category name to BuiltInCategory
                BuiltInCategory? builtInCategory = CategoryMapper.GetBuiltInCategory(categoryName);
                if (builtInCategory == null)
                    return $"Error: Unknown category '{categoryName}'. Supported categories: Walls, Doors, Windows, Floors, Rooms, Structural Columns, Structural Framing";

                // Start with base collector
                FilteredElementCollector collector = new FilteredElementCollector(_doc)
                    .OfCategory(builtInCategory.Value)
                    .WhereElementIsNotElementType();

                // Apply level filter if specified (use cache)
                Level level = null;
                if (!string.IsNullOrEmpty(levelName))
                {
                    level = _cache.FindLevel(levelName);

                    if (level == null)
                        return $"Error: Level '{levelName}' not found";

                    collector = collector.WherePasses(new ElementLevelFilter(level.Id));
                }

                List<Element> elementsToDelete = collector.ToList();

                // Apply wall function filter if specified and category is Walls
                if (builtInCategory == BuiltInCategory.OST_Walls && !string.IsNullOrEmpty(wallFunction) && wallFunction != "all")
                {
                    bool filterStructural = wallFunction.ToLower() == "structural";
                    elementsToDelete = elementsToDelete
                        .Where(e => e is Wall wall && CategoryMapper.IsStructuralWall(wall) == filterStructural)
                        .ToList();
                }

                if (elementsToDelete.Count == 0)
                {
                    string filterInfo = string.IsNullOrEmpty(levelName) ? "" : $" on level '{levelName}'";
                    string wallInfo = string.IsNullOrEmpty(wallFunction) || wallFunction == "all" ? "" : $" ({wallFunction})";
                    return $"No {categoryName}{wallInfo} found{filterInfo} to delete.";
                }

                // Dry run - just return count
                if (dryRun)
                {
                    string filterInfo = string.IsNullOrEmpty(levelName) ? "" : $" on level '{levelName}'";
                    string wallInfo = string.IsNullOrEmpty(wallFunction) || wallFunction == "all" ? "" : $" ({wallFunction})";

                    // Build sample list (first 5 elements)
                    var sampleElements = elementsToDelete.Take(5).Select(e =>
                        $"  - ID: {e.Id.Value}, Type: {GetElementTypeName(e)}").ToList();
                    string sampleList = string.Join("\n", sampleElements);
                    if (elementsToDelete.Count > 5)
                        sampleList += $"\n  ... and {elementsToDelete.Count - 5} more";

                    return $"DRY RUN: Found {elementsToDelete.Count} {categoryName}{wallInfo}{filterInfo} that would be deleted:\n{sampleList}\n\n" +
                           $"To actually delete these elements, set dryRun to false.";
                }

                // Actually delete elements - use batch delete for performance
                using (Transaction trans = new Transaction(_doc, $"Delete {categoryName}"))
                {
                    trans.Start();

                    // Batch delete - much faster than deleting one by one!
                    ICollection<ElementId> idsToDelete = elementsToDelete.Select(e => e.Id).ToList();
                    int totalCount = idsToDelete.Count;

                    try
                    {
                        _doc.Delete(idsToDelete);
                        trans.Commit();

                        string filterInfo = string.IsNullOrEmpty(levelName) ? "" : $" from level '{levelName}'";
                        string wallInfo = string.IsNullOrEmpty(wallFunction) || wallFunction == "all" ? "" : $" ({wallFunction})";
                        return $"Successfully deleted {totalCount} {categoryName}{wallInfo}{filterInfo}";
                    }
                    catch (Exception ex)
                    {
                        trans.RollBack();
                        return $"Error during batch delete: {ex.Message}";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error deleting elements: {ex.Message}";
            }
        }

        /// <summary>
        /// Delete elements between two grid lines
        /// </summary>
        public string DeleteElementsBetweenGrids(string gridName1, string gridName2, string categoryName, string levelName = null, bool dryRun = true)
        {
            try
            {
                // Find grids from cache
                var grid1 = _cache.FindGrid(gridName1);
                var grid2 = _cache.FindGrid(gridName2);

                if (grid1 == null) return $"Error: Grid '{gridName1}' not found";
                if (grid2 == null) return $"Error: Grid '{gridName2}' not found";

                // Get grid curves
                Curve curve1 = grid1.Curve;
                Curve curve2 = grid2.Curve;

                // Determine bounding region between grids
                BoundingBoxXYZ gridBounds = GridHelpers.GetBoundsBetweenGrids(curve1, curve2);

                // Map category name to BuiltInCategory
                BuiltInCategory? builtInCategory = CategoryMapper.GetBuiltInCategory(categoryName);
                if (builtInCategory == null)
                    return $"Error: Unknown category '{categoryName}'";

                // Get elements in category
                FilteredElementCollector collector = new FilteredElementCollector(_doc)
                    .OfCategory(builtInCategory.Value)
                    .WhereElementIsNotElementType();

                // Apply level filter if specified (use cache)
                Level level = null;
                if (!string.IsNullOrEmpty(levelName))
                {
                    level = _cache.FindLevel(levelName);

                    if (level == null)
                        return $"Error: Level '{levelName}' not found";

                    collector = collector.WherePasses(new ElementLevelFilter(level.Id));
                }

                // Filter elements between grids
                var elementsToDelete = collector.ToList()
                    .Where(e => GridHelpers.IsElementBetweenGrids(e, gridBounds))
                    .ToList();

                if (elementsToDelete.Count == 0)
                {
                    string filterInfo = string.IsNullOrEmpty(levelName) ? "" : $" on level '{levelName}'";
                    return $"No {categoryName} found between grids '{gridName1}' and '{gridName2}'{filterInfo}.";
                }

                // Dry run - just return count
                if (dryRun)
                {
                    string filterInfo = string.IsNullOrEmpty(levelName) ? "" : $" on level '{levelName}'";

                    var sampleElements = elementsToDelete.Take(5).Select(e =>
                        $"  - ID: {e.Id.Value}, Type: {GetElementTypeName(e)}").ToList();
                    string sampleList = string.Join("\n", sampleElements);
                    if (elementsToDelete.Count > 5)
                        sampleList += $"\n  ... and {elementsToDelete.Count - 5} more";

                    return $"DRY RUN: Found {elementsToDelete.Count} {categoryName} between grids '{gridName1}' and '{gridName2}'{filterInfo}:\n{sampleList}\n\n" +
                           $"To actually delete these elements, set dryRun to false.";
                }

                // Actually delete elements
                using (Transaction trans = new Transaction(_doc, $"Delete {categoryName} between grids"))
                {
                    trans.Start();

                    ICollection<ElementId> idsToDelete = elementsToDelete.Select(e => e.Id).ToList();
                    int totalCount = idsToDelete.Count;

                    try
                    {
                        _doc.Delete(idsToDelete);
                        trans.Commit();

                        string filterInfo = string.IsNullOrEmpty(levelName) ? "" : $" from level '{levelName}'";
                        return $"Successfully deleted {totalCount} {categoryName} between grids '{gridName1}' and '{gridName2}'{filterInfo}";
                    }
                    catch (Exception ex)
                    {
                        trans.RollBack();
                        return $"Error during batch delete: {ex.Message}";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error deleting elements between grids: {ex.Message}";
            }
        }

        /// <summary>
        /// Get element type name
        /// </summary>
        private string GetElementTypeName(Element element)
        {
            ElementId typeId = element.GetTypeId();
            if (typeId != ElementId.InvalidElementId)
            {
                Element typeElement = _doc.GetElement(typeId);
                if (typeElement != null)
                    return typeElement.Name;
            }
            return element.Name ?? "Unknown";
        }
    }
}
