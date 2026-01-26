using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Structor.Core.Abstractions;
using Structor.Core.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Structor.Commands.View
{
    /// <summary>
    /// Manages view visibility operations for hiding, showing, and isolating elements by category.
    /// Supports both category-level visibility control and element-level filtering by level.
    /// </summary>
    public class ViewVisibilityManager
    {
        private readonly UIDocument _uidoc;
        private readonly Document _doc;
        private readonly IElementCache _cache;

        public ViewVisibilityManager(UIDocument uidoc, IElementCache cache)
        {
            _uidoc = uidoc ?? throw new ArgumentNullException(nameof(uidoc));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
            _doc = uidoc.Document;
        }

        /// <summary>
        /// Hide elements by category, optionally filtered by level.
        /// When no level filter: Uses View.SetCategoryHidden() for permanent category hiding.
        /// When with level filter: Uses View.HideElements() on specific elements from that level.
        /// </summary>
        /// <param name="categoryNames">Array of category names to hide (supports English and Hebrew)</param>
        /// <param name="levelName">Optional level name to filter elements</param>
        /// <returns>Result message with details of what was hidden</returns>
        public string HideCategories(string[] categoryNames, string levelName = null)
        {
            try
            {
                // Validate input
                if (categoryNames == null || categoryNames.Length == 0)
                    return "Error: No categories specified to hide.";

                // Validate active view is graphical
                Autodesk.Revit.DB.View activeView = _uidoc.ActiveView;
                string viewValidation = ValidateGraphicalView(activeView);
                if (viewValidation != null)
                    return viewValidation;

                // Resolve categories
                var resolvedCategories = ResolveCategoriesWithValidation(categoryNames);
                if (resolvedCategories.HasErrors)
                    return resolvedCategories.ErrorMessage;

                // Validate level if specified
                Level level = null;
                if (!string.IsNullOrEmpty(levelName))
                {
                    level = _cache.FindLevel(levelName);
                    if (level == null)
                        return $"Error: Level '{levelName}' not found. Available levels: {GetAvailableLevelNames()}";
                }

                var results = new StringBuilder();
                int totalHiddenCount = 0;

                using (Transaction trans = new Transaction(_doc, "Hide Categories"))
                {
                    trans.Start();

                    try
                    {
                        if (level == null)
                        {
                            // No level filter - use SetCategoryHidden for entire category
                            foreach (var kvp in resolvedCategories.Categories)
                            {
                                string categoryName = kvp.Key;
                                BuiltInCategory builtInCat = kvp.Value;

                                Category category = GetCategoryFromBuiltIn(builtInCat);
                                if (category == null)
                                {
                                    results.AppendLine($"  - {categoryName}: Category not available in document");
                                    continue;
                                }

                                // Check if category can be hidden in this view
                                if (!activeView.CanCategoryBeHidden(category.Id))
                                {
                                    results.AppendLine($"  - {categoryName}: Cannot be hidden in this view type");
                                    continue;
                                }

                                // Check if already hidden
                                if (activeView.GetCategoryHidden(category.Id))
                                {
                                    results.AppendLine($"  - {categoryName}: Already hidden");
                                    continue;
                                }

                                activeView.SetCategoryHidden(category.Id, true);
                                results.AppendLine($"  - {categoryName}: Category hidden");
                                totalHiddenCount++;
                            }
                        }
                        else
                        {
                            // Level filter specified - collect and hide individual elements
                            foreach (var kvp in resolvedCategories.Categories)
                            {
                                string categoryName = kvp.Key;
                                BuiltInCategory builtInCat = kvp.Value;

                                var elementsToHide = CollectElementsForCategory(builtInCat, level, activeView);

                                if (elementsToHide.Count == 0)
                                {
                                    results.AppendLine($"  - {categoryName}: No visible elements found on level '{levelName}'");
                                    continue;
                                }

                                // Filter to only elements that can be hidden
                                var hideableElements = elementsToHide
                                    .Where(e => e.CanBeHidden(activeView) && !e.IsHidden(activeView))
                                    .Select(e => e.Id)
                                    .ToList();

                                if (hideableElements.Count == 0)
                                {
                                    results.AppendLine($"  - {categoryName}: All {elementsToHide.Count} elements already hidden or cannot be hidden");
                                    continue;
                                }

                                activeView.HideElements(hideableElements);
                                results.AppendLine($"  - {categoryName}: {hideableElements.Count} element(s) hidden on level '{levelName}'");
                                totalHiddenCount += hideableElements.Count;
                            }
                        }

                        trans.Commit();

                        string summary = level == null
                            ? $"Hide operation completed. {totalHiddenCount} categor(ies) hidden in view '{activeView.Name}'."
                            : $"Hide operation completed. {totalHiddenCount} element(s) hidden on level '{levelName}' in view '{activeView.Name}'.";

                        return $"{summary}\n\nDetails:\n{results}";
                    }
                    catch (Exception ex)
                    {
                        trans.RollBack();
                        return $"Error during hide operation: {ex.Message}";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error hiding categories: {ex.Message}";
            }
        }

        /// <summary>
        /// Show hidden elements by category, optionally filtered by level.
        /// When no level filter: Uses View.SetCategoryHidden(false) to show entire category.
        /// When with level filter: Uses View.UnhideElements() on specific elements from that level.
        /// </summary>
        /// <param name="categoryNames">Array of category names to show (supports English and Hebrew)</param>
        /// <param name="levelName">Optional level name to filter elements</param>
        /// <returns>Result message with details of what was shown</returns>
        public string ShowCategories(string[] categoryNames, string levelName = null)
        {
            try
            {
                // Validate input
                if (categoryNames == null || categoryNames.Length == 0)
                    return "Error: No categories specified to show.";

                // Validate active view is graphical
                Autodesk.Revit.DB.View activeView = _uidoc.ActiveView;
                string viewValidation = ValidateGraphicalView(activeView);
                if (viewValidation != null)
                    return viewValidation;

                // Resolve categories
                var resolvedCategories = ResolveCategoriesWithValidation(categoryNames);
                if (resolvedCategories.HasErrors)
                    return resolvedCategories.ErrorMessage;

                // Validate level if specified
                Level level = null;
                if (!string.IsNullOrEmpty(levelName))
                {
                    level = _cache.FindLevel(levelName);
                    if (level == null)
                        return $"Error: Level '{levelName}' not found. Available levels: {GetAvailableLevelNames()}";
                }

                var results = new StringBuilder();
                int totalShownCount = 0;

                using (Transaction trans = new Transaction(_doc, "Show Categories"))
                {
                    trans.Start();

                    try
                    {
                        if (level == null)
                        {
                            // No level filter - use SetCategoryHidden(false) for entire category
                            foreach (var kvp in resolvedCategories.Categories)
                            {
                                string categoryName = kvp.Key;
                                BuiltInCategory builtInCat = kvp.Value;

                                Category category = GetCategoryFromBuiltIn(builtInCat);
                                if (category == null)
                                {
                                    results.AppendLine($"  - {categoryName}: Category not available in document");
                                    continue;
                                }

                                // Check if already visible
                                if (!activeView.GetCategoryHidden(category.Id))
                                {
                                    results.AppendLine($"  - {categoryName}: Already visible");
                                    continue;
                                }

                                activeView.SetCategoryHidden(category.Id, false);
                                results.AppendLine($"  - {categoryName}: Category shown");
                                totalShownCount++;
                            }
                        }
                        else
                        {
                            // Level filter specified - collect and unhide individual elements
                            foreach (var kvp in resolvedCategories.Categories)
                            {
                                string categoryName = kvp.Key;
                                BuiltInCategory builtInCat = kvp.Value;

                                // For unhiding, we need to get ALL elements including hidden ones
                                var allElements = CollectAllElementsForCategory(builtInCat, level);

                                if (allElements.Count == 0)
                                {
                                    results.AppendLine($"  - {categoryName}: No elements found on level '{levelName}'");
                                    continue;
                                }

                                // Filter to only hidden elements that can be unhidden
                                var hiddenElements = allElements
                                    .Where(e => e.IsHidden(activeView) && e.CanBeHidden(activeView))
                                    .Select(e => e.Id)
                                    .ToList();

                                if (hiddenElements.Count == 0)
                                {
                                    results.AppendLine($"  - {categoryName}: No hidden elements found on level '{levelName}'");
                                    continue;
                                }

                                activeView.UnhideElements(hiddenElements);
                                results.AppendLine($"  - {categoryName}: {hiddenElements.Count} element(s) shown on level '{levelName}'");
                                totalShownCount += hiddenElements.Count;
                            }
                        }

                        trans.Commit();

                        string summary = level == null
                            ? $"Show operation completed. {totalShownCount} categor(ies) shown in view '{activeView.Name}'."
                            : $"Show operation completed. {totalShownCount} element(s) shown on level '{levelName}' in view '{activeView.Name}'.";

                        return $"{summary}\n\nDetails:\n{results}";
                    }
                    catch (Exception ex)
                    {
                        trans.RollBack();
                        return $"Error during show operation: {ex.Message}";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error showing categories: {ex.Message}";
            }
        }

        /// <summary>
        /// Isolate (show only) specified categories, hiding everything else temporarily.
        /// When no level filter: Uses View.IsolateCategoriesTemporary() for category isolation.
        /// When with level filter: Uses View.IsolateElementsTemporary() on specific elements.
        /// </summary>
        /// <param name="categoryNames">Array of category names to isolate (supports English and Hebrew)</param>
        /// <param name="levelName">Optional level name to filter elements</param>
        /// <returns>Result message with details of what was isolated</returns>
        public string IsolateCategories(string[] categoryNames, string levelName = null)
        {
            try
            {
                // Validate input
                if (categoryNames == null || categoryNames.Length == 0)
                    return "Error: No categories specified to isolate.";

                // Validate active view is graphical
                Autodesk.Revit.DB.View activeView = _uidoc.ActiveView;
                string viewValidation = ValidateGraphicalView(activeView);
                if (viewValidation != null)
                    return viewValidation;

                // Check if view supports temporary view modes
                if (activeView.TemporaryViewModes == null)
                    return $"Error: View '{activeView.Name}' does not support temporary view modes.";

                // Resolve categories
                var resolvedCategories = ResolveCategoriesWithValidation(categoryNames);
                if (resolvedCategories.HasErrors)
                    return resolvedCategories.ErrorMessage;

                // Validate level if specified
                Level level = null;
                if (!string.IsNullOrEmpty(levelName))
                {
                    level = _cache.FindLevel(levelName);
                    if (level == null)
                        return $"Error: Level '{levelName}' not found. Available levels: {GetAvailableLevelNames()}";
                }

                var results = new StringBuilder();
                int totalIsolatedCount = 0;

                using (Transaction trans = new Transaction(_doc, "Isolate Categories"))
                {
                    trans.Start();

                    try
                    {
                        if (level == null)
                        {
                            // No level filter - use IsolateCategoriesTemporary for entire categories
                            var categoryIds = new List<ElementId>();

                            foreach (var kvp in resolvedCategories.Categories)
                            {
                                string categoryName = kvp.Key;
                                BuiltInCategory builtInCat = kvp.Value;

                                Category category = GetCategoryFromBuiltIn(builtInCat);
                                if (category == null)
                                {
                                    results.AppendLine($"  - {categoryName}: Category not available in document");
                                    continue;
                                }

                                categoryIds.Add(category.Id);
                                results.AppendLine($"  - {categoryName}: Isolated");
                                totalIsolatedCount++;
                            }

                            if (categoryIds.Count > 0)
                            {
                                activeView.IsolateCategoriesTemporary(categoryIds);
                            }
                            else
                            {
                                trans.RollBack();
                                return "Error: No valid categories found to isolate.";
                            }
                        }
                        else
                        {
                            // Level filter specified - collect and isolate individual elements
                            var allElementIds = new List<ElementId>();

                            foreach (var kvp in resolvedCategories.Categories)
                            {
                                string categoryName = kvp.Key;
                                BuiltInCategory builtInCat = kvp.Value;

                                var elementsToIsolate = CollectElementsForCategory(builtInCat, level, activeView);

                                if (elementsToIsolate.Count == 0)
                                {
                                    results.AppendLine($"  - {categoryName}: No visible elements found on level '{levelName}'");
                                    continue;
                                }

                                // Filter to elements that can be isolated (must be visible/hideable)
                                var isolatableElements = elementsToIsolate
                                    .Where(e => e.CanBeHidden(activeView))
                                    .Select(e => e.Id)
                                    .ToList();

                                allElementIds.AddRange(isolatableElements);
                                results.AppendLine($"  - {categoryName}: {isolatableElements.Count} element(s) on level '{levelName}'");
                                totalIsolatedCount += isolatableElements.Count;
                            }

                            if (allElementIds.Count > 0)
                            {
                                activeView.IsolateElementsTemporary(allElementIds);
                            }
                            else
                            {
                                trans.RollBack();
                                return $"Error: No isolatable elements found on level '{levelName}'.";
                            }
                        }

                        trans.Commit();

                        string summary = level == null
                            ? $"Isolate operation completed. {totalIsolatedCount} categor(ies) isolated in view '{activeView.Name}'."
                            : $"Isolate operation completed. {totalIsolatedCount} element(s) isolated on level '{levelName}' in view '{activeView.Name}'.";

                        return $"{summary}\n\nDetails:\n{results}\n\nNote: Use ResetView() to restore normal visibility.";
                    }
                    catch (Exception ex)
                    {
                        trans.RollBack();
                        return $"Error during isolate operation: {ex.Message}";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error isolating categories: {ex.Message}";
            }
        }

        /// <summary>
        /// Reset view to show all elements by:
        /// 1. Disabling temporary hide/isolate mode
        /// 2. Unhiding all permanently hidden elements
        /// 3. Showing all hidden categories
        /// </summary>
        /// <returns>Result message confirming the reset</returns>
        public string ResetView()
        {
            try
            {
                // Validate active view is graphical
                Autodesk.Revit.DB.View activeView = _uidoc.ActiveView;
                string viewValidation = ValidateGraphicalView(activeView);
                if (viewValidation != null)
                    return viewValidation;

                var results = new StringBuilder();
                int actionsPerformed = 0;

                using (Transaction trans = new Transaction(_doc, "Reset View Visibility"))
                {
                    trans.Start();

                    try
                    {
                        // 1. Disable temporary hide/isolate mode
                        if (activeView.TemporaryViewModes != null)
                        {
                            bool wasInTempMode = activeView.IsInTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate);
                            if (wasInTempMode)
                            {
                                activeView.DisableTemporaryViewMode(TemporaryViewMode.TemporaryHideIsolate);
                                results.AppendLine("- Disabled temporary hide/isolate mode");
                                actionsPerformed++;
                            }
                        }

                        // 2. Unhide all permanently hidden elements in this view
                        // IMPORTANT: Use document-wide collector, not view collector
                        // View collector only returns VISIBLE elements, so hidden ones won't be found!
                        var hiddenElements = new FilteredElementCollector(_doc)
                            .WhereElementIsNotElementType()
                            .Where(e => e.IsHidden(activeView) && e.CanBeHidden(activeView))
                            .Select(e => e.Id)
                            .ToList();

                        if (hiddenElements.Count > 0)
                        {
                            activeView.UnhideElements(hiddenElements);
                            results.AppendLine($"- Unhid {hiddenElements.Count} permanently hidden elements");
                            actionsPerformed++;
                        }

                        // 3. Show all hidden categories
                        int categoriesShown = 0;
                        foreach (Category cat in _doc.Settings.Categories)
                        {
                            try
                            {
                                if (cat != null && activeView.CanCategoryBeHidden(cat.Id))
                                {
                                    if (activeView.GetCategoryHidden(cat.Id))
                                    {
                                        activeView.SetCategoryHidden(cat.Id, false);
                                        categoriesShown++;
                                    }
                                }
                            }
                            catch { /* Skip categories that can't be modified */ }
                        }

                        if (categoriesShown > 0)
                        {
                            results.AppendLine($"- Showed {categoriesShown} hidden categories");
                            actionsPerformed++;
                        }

                        trans.Commit();

                        // Force view refresh to ensure visibility changes are applied immediately
                        _uidoc.RefreshActiveView();

                        if (actionsPerformed > 0)
                        {
                            return $"View '{activeView.Name}' reset successfully. All elements should now be visible.\n\nActions performed:\n{results}";
                        }
                        else
                        {
                            return $"View '{activeView.Name}' was already showing all elements. No changes needed.";
                        }
                    }
                    catch (Exception ex)
                    {
                        trans.RollBack();
                        return $"Error during reset operation: {ex.Message}";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error resetting view: {ex.Message}";
            }
        }

        #region Element-Level Visibility Methods

        /// <summary>
        /// Select specific elements by their ElementIds (add to Revit selection set).
        /// Does NOT hide other elements - just highlights the selection.
        /// </summary>
        /// <param name="elementIdStrings">Array of Revit element IDs as strings (e.g., "123", "456")</param>
        /// <param name="clearExisting">Clear existing selection before selecting new elements (default: true)</param>
        /// <returns>Result message with details of what was selected</returns>
        public string SelectElements(string[] elementIdStrings, bool clearExisting = true)
        {
            try
            {
                // Validate input
                if (elementIdStrings == null || elementIdStrings.Length == 0)
                    return "Error: No element IDs specified to select.";

                var elementIdObjects = new List<ElementId>();
                var results = new StringBuilder();
                int successCount = 0;
                int failCount = 0;

                // Parse and validate all ElementIds
                foreach (string idStr in elementIdStrings)
                {
                    if (string.IsNullOrWhiteSpace(idStr))
                        continue;

                    string trimmedId = idStr.Trim();

                    if (!long.TryParse(trimmedId, out long idValue))
                    {
                        results.AppendLine($"  - {trimmedId}: Invalid element ID (not a number)");
                        failCount++;
                        continue;
                    }

                    try
                    {
                        ElementId elemId = new ElementId(idValue);
                        Element element = _doc.GetElement(elemId);

                        if (element == null)
                        {
                            results.AppendLine($"  - {trimmedId}: Element not found in document");
                            failCount++;
                            continue;
                        }

                        elementIdObjects.Add(elemId);
                        results.AppendLine($"  - {trimmedId} ({element.Name}): Selected");
                        successCount++;
                    }
                    catch (Exception ex)
                    {
                        results.AppendLine($"  - {trimmedId}: Error processing - {ex.Message}");
                        failCount++;
                    }
                }

                if (elementIdObjects.Count == 0)
                {
                    return $"Error: No valid elements found to select.\n\nDetails:\n{results}";
                }

                // Get current selection if not clearing
                ICollection<ElementId> newSelection;
                if (clearExisting)
                {
                    newSelection = elementIdObjects;
                }
                else
                {
                    var currentSelection = _uidoc.Selection.GetElementIds().ToList();
                    currentSelection.AddRange(elementIdObjects);
                    newSelection = currentSelection;
                }

                // Set the selection - this is a UI operation, no transaction needed
                _uidoc.Selection.SetElementIds(newSelection);

                string mode = clearExisting ? "replaced" : "added to";
                return $"Selection {mode}: {successCount} element(s) selected.\n\nDetails:\n{results}";
            }
            catch (Exception ex)
            {
                return $"Error selecting elements: {ex.Message}";
            }
        }

        /// <summary>
        /// Isolate specific elements by their ElementIds.
        /// Hides everything except the specified elements.
        /// </summary>
        /// <param name="elementIdStrings">Array of Revit element IDs as strings (e.g., "123", "456")</param>
        /// <returns>Result message with details of what was isolated</returns>
        public string IsolateElements(string[] elementIdStrings)
        {
            try
            {
                // Validate input
                if (elementIdStrings == null || elementIdStrings.Length == 0)
                    return "Error: No element IDs specified to isolate.";

                // Validate active view is graphical
                Autodesk.Revit.DB.View activeView = _uidoc.ActiveView;
                string viewValidation = ValidateGraphicalView(activeView);
                if (viewValidation != null)
                    return viewValidation;

                // Check if view supports temporary view modes
                if (activeView.TemporaryViewModes == null)
                    return $"Error: View '{activeView.Name}' does not support temporary view modes.";

                var elementIdObjects = new List<ElementId>();
                var results = new StringBuilder();
                int successCount = 0;
                int failCount = 0;

                // Parse and validate all ElementIds
                foreach (string idStr in elementIdStrings)
                {
                    if (string.IsNullOrWhiteSpace(idStr))
                        continue;

                    string trimmedId = idStr.Trim();

                    if (!long.TryParse(trimmedId, out long idValue))
                    {
                        results.AppendLine($"  - {trimmedId}: Invalid element ID (not a number)");
                        failCount++;
                        continue;
                    }

                    try
                    {
                        ElementId elemId = new ElementId(idValue);
                        Element element = _doc.GetElement(elemId);

                        if (element == null)
                        {
                            results.AppendLine($"  - {trimmedId}: Element not found in document");
                            failCount++;
                            continue;
                        }

                        // Check if element can be isolated (must be hideable)
                        if (!element.CanBeHidden(activeView))
                        {
                            results.AppendLine($"  - {trimmedId} ({element.Name}): Cannot be hidden in this view");
                            failCount++;
                            continue;
                        }

                        elementIdObjects.Add(elemId);
                        results.AppendLine($"  - {trimmedId} ({element.Name}): Added to isolation");
                        successCount++;
                    }
                    catch (Exception ex)
                    {
                        results.AppendLine($"  - {trimmedId}: Error processing - {ex.Message}");
                        failCount++;
                    }
                }

                if (elementIdObjects.Count == 0)
                {
                    return $"Error: No valid elements found to isolate.\n\nDetails:\n{results}";
                }

                using (Transaction trans = new Transaction(_doc, "Isolate Elements by ID"))
                {
                    trans.Start();

                    try
                    {
                        // Expand groups if any elements are groups (Revit API requirement)
                        var isolationIds = ExpandGroupsIfNeeded(elementIdObjects);

                        activeView.IsolateElementsTemporary(isolationIds);

                        trans.Commit();

                        return $"Isolation completed: {successCount} element(s) isolated in view '{activeView.Name}'.\n\n" +
                               $"Details:\n{results}\n\n" +
                               $"Note: Use ResetView() to restore normal visibility.";
                    }
                    catch (Exception ex)
                    {
                        trans.RollBack();
                        return $"Error during isolation: {ex.Message}";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error isolating elements by ID: {ex.Message}";
            }
        }

        /// <summary>
        /// Hide specific elements by their ElementIds.
        /// All other elements remain visible.
        /// </summary>
        /// <param name="elementIdStrings">Array of Revit element IDs as strings</param>
        /// <returns>Result message with details of what was hidden</returns>
        public string HideElementsByIds(string[] elementIdStrings)
        {
            try
            {
                // Validate input
                if (elementIdStrings == null || elementIdStrings.Length == 0)
                    return "Error: No element IDs specified to hide.";

                // Validate active view is graphical
                Autodesk.Revit.DB.View activeView = _uidoc.ActiveView;
                string viewValidation = ValidateGraphicalView(activeView);
                if (viewValidation != null)
                    return viewValidation;

                var elementIdObjects = new List<ElementId>();
                var results = new StringBuilder();
                int successCount = 0;
                int failCount = 0;

                // Parse and validate all ElementIds
                foreach (string idStr in elementIdStrings)
                {
                    if (string.IsNullOrWhiteSpace(idStr))
                        continue;

                    string trimmedId = idStr.Trim();

                    if (!long.TryParse(trimmedId, out long idValue))
                    {
                        results.AppendLine($"  - {trimmedId}: Invalid element ID (not a number)");
                        failCount++;
                        continue;
                    }

                    try
                    {
                        ElementId elemId = new ElementId(idValue);
                        Element element = _doc.GetElement(elemId);

                        if (element == null)
                        {
                            results.AppendLine($"  - {trimmedId}: Element not found in document");
                            failCount++;
                            continue;
                        }

                        // Check if element can be hidden
                        if (!element.CanBeHidden(activeView))
                        {
                            results.AppendLine($"  - {trimmedId} ({element.Name}): Cannot be hidden in this view");
                            failCount++;
                            continue;
                        }

                        // Check if already hidden
                        if (element.IsHidden(activeView))
                        {
                            results.AppendLine($"  - {trimmedId} ({element.Name}): Already hidden");
                            continue;
                        }

                        elementIdObjects.Add(elemId);
                        results.AppendLine($"  - {trimmedId} ({element.Name}): Hidden");
                        successCount++;
                    }
                    catch (Exception ex)
                    {
                        results.AppendLine($"  - {trimmedId}: Error processing - {ex.Message}");
                        failCount++;
                    }
                }

                if (elementIdObjects.Count == 0)
                {
                    return $"No elements to hide (all may already be hidden or invalid).\n\nDetails:\n{results}";
                }

                using (Transaction trans = new Transaction(_doc, "Hide Elements by ID"))
                {
                    trans.Start();

                    try
                    {
                        activeView.HideElements(elementIdObjects);

                        trans.Commit();

                        return $"Hide operation completed: {successCount} element(s) hidden in view '{activeView.Name}'.\n\n" +
                               $"Details:\n{results}";
                    }
                    catch (Exception ex)
                    {
                        trans.RollBack();
                        return $"Error during hide operation: {ex.Message}";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error hiding elements by ID: {ex.Message}";
            }
        }

        /// <summary>
        /// Show (unhide) specific elements by their ElementIds.
        /// </summary>
        /// <param name="elementIdStrings">Array of Revit element IDs as strings</param>
        /// <returns>Result message with details of what was shown</returns>
        public string ShowElementsByIds(string[] elementIdStrings)
        {
            try
            {
                // Validate input
                if (elementIdStrings == null || elementIdStrings.Length == 0)
                    return "Error: No element IDs specified to show.";

                // Validate active view is graphical
                Autodesk.Revit.DB.View activeView = _uidoc.ActiveView;
                string viewValidation = ValidateGraphicalView(activeView);
                if (viewValidation != null)
                    return viewValidation;

                var elementIdObjects = new List<ElementId>();
                var results = new StringBuilder();
                int successCount = 0;
                int failCount = 0;

                // Parse and validate all ElementIds
                foreach (string idStr in elementIdStrings)
                {
                    if (string.IsNullOrWhiteSpace(idStr))
                        continue;

                    string trimmedId = idStr.Trim();

                    if (!long.TryParse(trimmedId, out long idValue))
                    {
                        results.AppendLine($"  - {trimmedId}: Invalid element ID (not a number)");
                        failCount++;
                        continue;
                    }

                    try
                    {
                        ElementId elemId = new ElementId(idValue);
                        Element element = _doc.GetElement(elemId);

                        if (element == null)
                        {
                            results.AppendLine($"  - {trimmedId}: Element not found in document");
                            failCount++;
                            continue;
                        }

                        // Check if element is hidden
                        if (!element.IsHidden(activeView))
                        {
                            results.AppendLine($"  - {trimmedId} ({element.Name}): Already visible");
                            continue;
                        }

                        // Check if element can be unhidden
                        if (!element.CanBeHidden(activeView))
                        {
                            results.AppendLine($"  - {trimmedId} ({element.Name}): Cannot be modified in this view");
                            failCount++;
                            continue;
                        }

                        elementIdObjects.Add(elemId);
                        results.AppendLine($"  - {trimmedId} ({element.Name}): Shown");
                        successCount++;
                    }
                    catch (Exception ex)
                    {
                        results.AppendLine($"  - {trimmedId}: Error processing - {ex.Message}");
                        failCount++;
                    }
                }

                if (elementIdObjects.Count == 0)
                {
                    return $"No elements to show (all may already be visible or invalid).\n\nDetails:\n{results}";
                }

                using (Transaction trans = new Transaction(_doc, "Show Elements by ID"))
                {
                    trans.Start();

                    try
                    {
                        activeView.UnhideElements(elementIdObjects);

                        trans.Commit();

                        return $"Show operation completed: {successCount} element(s) shown in view '{activeView.Name}'.\n\n" +
                               $"Details:\n{results}";
                    }
                    catch (Exception ex)
                    {
                        trans.RollBack();
                        return $"Error during show operation: {ex.Message}";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error showing elements by ID: {ex.Message}";
            }
        }

        /// <summary>
        /// Expand element list to include all group members if any elements are groups.
        /// Revit API requirement: IsolateElementsTemporary() must include all group members.
        /// </summary>
        private List<ElementId> ExpandGroupsIfNeeded(List<ElementId> elementIds)
        {
            var expandedIds = new List<ElementId>(elementIds);

            foreach (var elemId in elementIds.ToList())
            {
                Element element = _doc.GetElement(elemId);

                // Check if element is a group
                if (element is Group group)
                {
                    // Get all members of the group
                    var memberIds = group.GetMemberIds();
                    foreach (var memberId in memberIds)
                    {
                        if (!expandedIds.Contains(memberId))
                        {
                            expandedIds.Add(memberId);
                        }
                    }
                }
            }

            return expandedIds;
        }

        #endregion

        #region Private Helper Methods

        /// <summary>
        /// Validates that the active view is a graphical view that supports visibility operations.
        /// </summary>
        private string ValidateGraphicalView(Autodesk.Revit.DB.View view)
        {
            if (view == null)
                return "Error: No active view found.";

            // Check for non-graphical view types
            ViewType viewType = view.ViewType;

            switch (viewType)
            {
                case ViewType.Schedule:
                    return $"Error: Cannot modify visibility in schedule view '{view.Name}'. Please activate a graphical view (floor plan, section, 3D, etc.).";

                case ViewType.Legend:
                    return $"Error: Cannot modify visibility in legend view '{view.Name}'. Please activate a graphical view.";

                case ViewType.DrawingSheet:
                    return $"Error: Cannot modify visibility on sheet '{view.Name}'. Please activate a graphical view.";

                case ViewType.Report:
                    return $"Error: Cannot modify visibility in report view '{view.Name}'. Please activate a graphical view.";

                case ViewType.ProjectBrowser:
                case ViewType.SystemBrowser:
                    return $"Error: Cannot modify visibility in browser view. Please activate a graphical view.";

                case ViewType.Internal:
                    return $"Error: Cannot modify visibility in internal view. Please activate a graphical view.";

                case ViewType.Undefined:
                    return $"Error: View type is undefined. Please activate a valid graphical view.";
            }

            // Valid graphical view types: FloorPlan, CeilingPlan, Elevation, Section,
            // ThreeD, Detail, DraftingView, EngineeringPlan, AreaPlan, Walkthrough, Rendering
            return null;
        }

        /// <summary>
        /// Resolves category names to BuiltInCategory values with comprehensive validation.
        /// </summary>
        private CategoryResolutionResult ResolveCategoriesWithValidation(string[] categoryNames)
        {
            var result = new CategoryResolutionResult();
            var invalidCategories = new List<string>();

            foreach (string name in categoryNames)
            {
                if (string.IsNullOrWhiteSpace(name))
                    continue;

                BuiltInCategory? builtInCat = CategoryMapper.GetBuiltInCategory(name.Trim());
                if (builtInCat.HasValue)
                {
                    result.Categories[name.Trim()] = builtInCat.Value;
                }
                else
                {
                    invalidCategories.Add(name.Trim());
                }
            }

            if (invalidCategories.Count > 0 && result.Categories.Count == 0)
            {
                result.HasErrors = true;
                result.ErrorMessage = $"Error: Unknown categor(ies): {string.Join(", ", invalidCategories)}.\n\n{CategoryMapper.GetSupportedCategoriesMessage()}";
            }
            else if (invalidCategories.Count > 0)
            {
                // Partial success - some categories valid, some invalid
                // We'll process the valid ones but warn about invalid
                result.WarningMessage = $"Warning: Ignoring unknown categor(ies): {string.Join(", ", invalidCategories)}";
            }

            if (result.Categories.Count == 0 && !result.HasErrors)
            {
                result.HasErrors = true;
                result.ErrorMessage = "Error: No valid categories specified.";
            }

            return result;
        }

        /// <summary>
        /// Gets the Revit Category object from a BuiltInCategory enum value.
        /// </summary>
        private Category GetCategoryFromBuiltIn(BuiltInCategory builtInCategory)
        {
            try
            {
                return Category.GetCategory(_doc, builtInCategory);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Collects visible elements for a category, optionally filtered by level.
        /// Uses view-specific collector to get only visible elements.
        /// </summary>
        private List<Element> CollectElementsForCategory(BuiltInCategory category, Level level, Autodesk.Revit.DB.View view)
        {
            // Use view-specific collector for better performance and to get only visible elements
            FilteredElementCollector collector = new FilteredElementCollector(_doc, view.Id)
                .OfCategory(category)
                .WhereElementIsNotElementType();

            if (level != null)
            {
                collector = collector.WherePasses(new ElementLevelFilter(level.Id));
            }

            return collector.ToList();
        }

        /// <summary>
        /// Collects ALL elements for a category (including hidden) filtered by level.
        /// Used for unhiding operations where we need to find hidden elements.
        /// </summary>
        private List<Element> CollectAllElementsForCategory(BuiltInCategory category, Level level)
        {
            // Document-wide collector gets all elements including hidden ones
            FilteredElementCollector collector = new FilteredElementCollector(_doc)
                .OfCategory(category)
                .WhereElementIsNotElementType();

            if (level != null)
            {
                collector = collector.WherePasses(new ElementLevelFilter(level.Id));
            }

            return collector.ToList();
        }

        /// <summary>
        /// Gets a comma-separated list of available level names for error messages.
        /// </summary>
        private string GetAvailableLevelNames()
        {
            try
            {
                var levels = _cache.Levels;
                if (levels == null || levels.Count == 0)
                {
                    return "No levels found in project";
                }

                return string.Join(", ", levels.OrderBy(l => l.Elevation).Select(l => l.Name));
            }
            catch
            {
                return "Unable to retrieve level names";
            }
        }

        #endregion

        #region Helper Classes

        /// <summary>
        /// Result container for category resolution operations.
        /// </summary>
        private class CategoryResolutionResult
        {
            public Dictionary<string, BuiltInCategory> Categories { get; } = new Dictionary<string, BuiltInCategory>();
            public bool HasErrors { get; set; }
            public string ErrorMessage { get; set; }
            public string WarningMessage { get; set; }
        }

        #endregion
    }
}
