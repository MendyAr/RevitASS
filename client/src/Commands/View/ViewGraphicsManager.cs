using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json;
using Structor.Core.Abstractions;
using Structor.Core.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Structor.Commands.View
{
    /// <summary>
    /// Manages view graphics overrides (V/G) for categories and elements.
    /// </summary>
    public class ViewGraphicsManager
    {
        private readonly UIDocument _uidoc;
        private readonly Document _doc;
        private readonly IElementCache _cache;

        public ViewGraphicsManager(UIDocument uidoc, IElementCache cache)
        {
            _uidoc = uidoc ?? throw new ArgumentNullException(nameof(uidoc));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
            _doc = uidoc.Document;
        }

        /// <summary>
        /// Set V/G overrides for a category in the active view.
        /// </summary>
        public string SetCategoryOverrides(
            string categoryName,
            string projectionLineColor = null,
            int? projectionLineWeight = null,
            string projectionLinePattern = null,
            string surfaceForegroundColor = null,
            string surfaceBackgroundColor = null,
            int? surfaceTransparency = null,
            string cutLineColor = null,
            int? cutLineWeight = null,
            bool? halftone = null,
            bool? visible = null,
            string viewName = null)
        {
            try
            {
                // Get target view
                Autodesk.Revit.DB.View view = string.IsNullOrEmpty(viewName)
                    ? _uidoc.ActiveView
                    : FindViewByName(viewName);

                if (view == null)
                    return string.IsNullOrEmpty(viewName)
                        ? "Error: No active view found."
                        : $"Error: View '{viewName}' not found.";

                // Validate view type
                string viewValidation = ValidateGraphicalView(view);
                if (viewValidation != null)
                    return viewValidation;

                // Resolve category
                BuiltInCategory? builtInCat = CategoryMapper.GetBuiltInCategory(categoryName);
                if (!builtInCat.HasValue)
                    return $"Error: Unknown category '{categoryName}'. {CategoryMapper.GetSupportedCategoriesMessage()}";

                Category category = Category.GetCategory(_doc, builtInCat.Value);
                if (category == null)
                    return $"Error: Category '{categoryName}' not available in this document.";

                using (Transaction trans = new Transaction(_doc, "Set Category Overrides"))
                {
                    trans.Start();

                    try
                    {
                        // Handle visibility separately
                        if (visible.HasValue)
                        {
                            view.SetCategoryHidden(category.Id, !visible.Value);
                        }

                        // Build override settings
                        OverrideGraphicSettings ogs = view.GetCategoryOverrides(category.Id) ?? new OverrideGraphicSettings();

                        // Apply projection line settings
                        if (!string.IsNullOrEmpty(projectionLineColor))
                        {
                            Color color = ParseColor(projectionLineColor);
                            if (color != null)
                                ogs.SetProjectionLineColor(color);
                        }

                        if (projectionLineWeight.HasValue)
                        {
                            ogs.SetProjectionLineWeight(projectionLineWeight.Value);
                        }

                        if (!string.IsNullOrEmpty(projectionLinePattern))
                        {
                            ElementId patternId = FindLinePattern(projectionLinePattern);
                            if (patternId != ElementId.InvalidElementId)
                                ogs.SetProjectionLinePatternId(patternId);
                        }

                        // Apply surface settings
                        if (!string.IsNullOrEmpty(surfaceForegroundColor))
                        {
                            Color color = ParseColor(surfaceForegroundColor);
                            if (color != null)
                                ogs.SetSurfaceForegroundPatternColor(color);
                        }

                        if (!string.IsNullOrEmpty(surfaceBackgroundColor))
                        {
                            Color color = ParseColor(surfaceBackgroundColor);
                            if (color != null)
                                ogs.SetSurfaceBackgroundPatternColor(color);
                        }

                        if (surfaceTransparency.HasValue)
                        {
                            int transparency = Math.Max(0, Math.Min(100, surfaceTransparency.Value));
                            ogs.SetSurfaceTransparency(transparency);
                        }

                        // Apply cut settings
                        if (!string.IsNullOrEmpty(cutLineColor))
                        {
                            Color color = ParseColor(cutLineColor);
                            if (color != null)
                                ogs.SetCutLineColor(color);
                        }

                        if (cutLineWeight.HasValue)
                        {
                            ogs.SetCutLineWeight(cutLineWeight.Value);
                        }

                        // Apply halftone
                        if (halftone.HasValue)
                        {
                            ogs.SetHalftone(halftone.Value);
                        }

                        // Apply overrides to view
                        view.SetCategoryOverrides(category.Id, ogs);

                        trans.Commit();

                        return JsonConvert.SerializeObject(new
                        {
                            success = true,
                            viewName = view.Name,
                            categoryName = categoryName,
                            message = $"Applied V/G overrides to category '{categoryName}' in view '{view.Name}'"
                        }, Formatting.Indented);
                    }
                    catch (Exception ex)
                    {
                        trans.RollBack();
                        return $"Error applying category overrides: {ex.Message}";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error setting category overrides: {ex.Message}";
            }
        }

        /// <summary>
        /// Set graphic overrides for specific elements.
        /// </summary>
        public string SetElementOverrides(
            string[] elementIds,
            string projectionLineColor = null,
            int? projectionLineWeight = null,
            string surfaceForegroundColor = null,
            string surfaceBackgroundColor = null,
            int? surfaceTransparency = null,
            bool? halftone = null,
            bool clearOverrides = false,
            string viewName = null)
        {
            try
            {
                if (elementIds == null || elementIds.Length == 0)
                    return "Error: No element IDs specified.";

                // Get target view
                Autodesk.Revit.DB.View view = string.IsNullOrEmpty(viewName)
                    ? _uidoc.ActiveView
                    : FindViewByName(viewName);

                if (view == null)
                    return string.IsNullOrEmpty(viewName)
                        ? "Error: No active view found."
                        : $"Error: View '{viewName}' not found.";

                // Validate view type
                string viewValidation = ValidateGraphicalView(view);
                if (viewValidation != null)
                    return viewValidation;

                var results = new StringBuilder();
                int successCount = 0;
                int failCount = 0;

                using (Transaction trans = new Transaction(_doc, clearOverrides ? "Clear Element Overrides" : "Set Element Overrides"))
                {
                    trans.Start();

                    // Build override settings (only once for all elements)
                    OverrideGraphicSettings ogs = clearOverrides ? new OverrideGraphicSettings() : BuildElementOverrides(
                        projectionLineColor, projectionLineWeight,
                        surfaceForegroundColor, surfaceBackgroundColor,
                        surfaceTransparency, halftone);

                    foreach (string idStr in elementIds)
                    {
                        if (string.IsNullOrWhiteSpace(idStr))
                            continue;

                        string trimmedId = idStr.Trim();

                        if (!long.TryParse(trimmedId, out long idValue))
                        {
                            results.AppendLine($"  - {trimmedId}: Invalid element ID");
                            failCount++;
                            continue;
                        }

                        try
                        {
                            ElementId elemId = new ElementId(idValue);
                            Element element = _doc.GetElement(elemId);

                            if (element == null)
                            {
                                results.AppendLine($"  - {trimmedId}: Element not found");
                                failCount++;
                                continue;
                            }

                            view.SetElementOverrides(elemId, ogs);
                            results.AppendLine($"  - {trimmedId} ({element.Name}): {(clearOverrides ? "Cleared" : "Applied")}");
                            successCount++;
                        }
                        catch (Exception ex)
                        {
                            results.AppendLine($"  - {trimmedId}: Error - {ex.Message}");
                            failCount++;
                        }
                    }

                    trans.Commit();

                    string action = clearOverrides ? "Cleared" : "Applied";
                    return JsonConvert.SerializeObject(new
                    {
                        success = successCount > 0,
                        viewName = view.Name,
                        elementsProcessed = successCount,
                        elementsFailed = failCount,
                        message = $"{action} overrides for {successCount} element(s) in view '{view.Name}'",
                        details = results.ToString()
                    }, Formatting.Indented);
                }
            }
            catch (Exception ex)
            {
                return $"Error setting element overrides: {ex.Message}";
            }
        }

        #region Helper Methods

        private OverrideGraphicSettings BuildElementOverrides(
            string projectionLineColor,
            int? projectionLineWeight,
            string surfaceForegroundColor,
            string surfaceBackgroundColor,
            int? surfaceTransparency,
            bool? halftone)
        {
            OverrideGraphicSettings ogs = new OverrideGraphicSettings();

            if (!string.IsNullOrEmpty(projectionLineColor))
            {
                Color color = ParseColor(projectionLineColor);
                if (color != null)
                    ogs.SetProjectionLineColor(color);
            }

            if (projectionLineWeight.HasValue)
            {
                ogs.SetProjectionLineWeight(projectionLineWeight.Value);
            }

            if (!string.IsNullOrEmpty(surfaceForegroundColor))
            {
                Color color = ParseColor(surfaceForegroundColor);
                if (color != null)
                    ogs.SetSurfaceForegroundPatternColor(color);
            }

            if (!string.IsNullOrEmpty(surfaceBackgroundColor))
            {
                Color color = ParseColor(surfaceBackgroundColor);
                if (color != null)
                    ogs.SetSurfaceBackgroundPatternColor(color);
            }

            if (surfaceTransparency.HasValue)
            {
                int transparency = Math.Max(0, Math.Min(100, surfaceTransparency.Value));
                ogs.SetSurfaceTransparency(transparency);
            }

            if (halftone.HasValue)
            {
                ogs.SetHalftone(halftone.Value);
            }

            return ogs;
        }

        private Color ParseColor(string colorStr)
        {
            if (string.IsNullOrEmpty(colorStr))
                return null;

            var parts = colorStr.Split(',');
            if (parts.Length != 3)
                return null;

            if (byte.TryParse(parts[0].Trim(), out byte r) &&
                byte.TryParse(parts[1].Trim(), out byte g) &&
                byte.TryParse(parts[2].Trim(), out byte b))
            {
                return new Color(r, g, b);
            }

            return null;
        }

        private ElementId FindLinePattern(string patternName)
        {
            try
            {
                var pattern = new FilteredElementCollector(_doc)
                    .OfClass(typeof(LinePatternElement))
                    .Cast<LinePatternElement>()
                    .FirstOrDefault(lp => lp.Name.Equals(patternName, StringComparison.OrdinalIgnoreCase));

                return pattern?.Id ?? ElementId.InvalidElementId;
            }
            catch
            {
                return ElementId.InvalidElementId;
            }
        }

        private Autodesk.Revit.DB.View FindViewByName(string name)
        {
            return new FilteredElementCollector(_doc)
                .OfClass(typeof(Autodesk.Revit.DB.View))
                .Cast<Autodesk.Revit.DB.View>()
                .FirstOrDefault(v => !v.IsTemplate &&
                    v.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        private string ValidateGraphicalView(Autodesk.Revit.DB.View view)
        {
            if (view == null)
                return "Error: No view found.";

            ViewType viewType = view.ViewType;

            switch (viewType)
            {
                case ViewType.Schedule:
                    return $"Error: Cannot modify graphics in schedule view '{view.Name}'.";
                case ViewType.Legend:
                    return $"Error: Cannot modify graphics in legend view '{view.Name}'.";
                case ViewType.DrawingSheet:
                    return $"Error: Cannot modify graphics on sheet '{view.Name}'.";
                case ViewType.Report:
                case ViewType.ProjectBrowser:
                case ViewType.SystemBrowser:
                case ViewType.Internal:
                case ViewType.Undefined:
                    return $"Error: Cannot modify graphics in this view type.";
            }

            return null;
        }

        #endregion
    }
}
