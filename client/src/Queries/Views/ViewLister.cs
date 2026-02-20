using Autodesk.Revit.DB;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Structor.Queries.Views
{
    /// <summary>
    /// Lists views and view templates in the Revit project.
    /// </summary>
    public class ViewLister
    {
        private readonly Document _doc;

        public ViewLister(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// List all views in the project, optionally filtered by type.
        /// </summary>
        public string ListViews(string viewType = null, bool includeTemplates = false, int limit = 100)
        {
            try
            {
                var collector = new FilteredElementCollector(_doc)
                    .OfClass(typeof(View));

                var views = collector.Cast<View>()
                    .Where(v => !v.IsTemplate || includeTemplates)
                    .Where(v => v.ViewType != ViewType.Internal)
                    .Where(v => v.ViewType != ViewType.ProjectBrowser)
                    .Where(v => v.ViewType != ViewType.SystemBrowser)
                    .Where(v => v.ViewType != ViewType.Undefined);

                // Filter by view type if specified
                if (!string.IsNullOrEmpty(viewType) && viewType != "All")
                {
                    ViewType? targetType = ParseViewType(viewType);
                    if (targetType.HasValue)
                    {
                        views = views.Where(v => v.ViewType == targetType.Value);
                    }
                }

                var viewList = views
                    .OrderBy(v => v.ViewType.ToString())
                    .ThenBy(v => v.Name)
                    .Take(limit)
                    .ToList();

                if (viewList.Count == 0)
                {
                    return viewType == null || viewType == "All"
                        ? "No views found in the project."
                        : $"No views of type '{viewType}' found in the project.";
                }

                var result = new
                {
                    totalCount = viewList.Count,
                    views = viewList.Select(v => new
                    {
                        id = v.Id.Value.ToString(),
                        name = v.Name,
                        viewType = v.ViewType.ToString(),
                        isTemplate = v.IsTemplate,
                        scale = GetViewScale(v),
                        detailLevel = v.DetailLevel.ToString(),
                        levelName = GetAssociatedLevelName(v),
                        hasViewTemplate = v.ViewTemplateId != ElementId.InvalidElementId,
                        viewTemplateName = GetViewTemplateName(v)
                    })
                };

                return JsonConvert.SerializeObject(result, Formatting.Indented);
            }
            catch (Exception ex)
            {
                return $"Error listing views: {ex.Message}";
            }
        }

        /// <summary>
        /// List all view templates in the project.
        /// </summary>
        public string ListViewTemplates(string viewType = null)
        {
            try
            {
                var collector = new FilteredElementCollector(_doc)
                    .OfClass(typeof(View));

                var templates = collector.Cast<View>()
                    .Where(v => v.IsTemplate);

                // Filter by view type if specified
                if (!string.IsNullOrEmpty(viewType) && viewType != "All")
                {
                    ViewType? targetType = ParseViewType(viewType);
                    if (targetType.HasValue)
                    {
                        templates = templates.Where(v => v.ViewType == targetType.Value);
                    }
                }

                var templateList = templates
                    .OrderBy(v => v.ViewType.ToString())
                    .ThenBy(v => v.Name)
                    .ToList();

                if (templateList.Count == 0)
                {
                    return viewType == null || viewType == "All"
                        ? "No view templates found in the project."
                        : $"No view templates for type '{viewType}' found in the project.";
                }

                var result = new
                {
                    totalCount = templateList.Count,
                    templates = templateList.Select(v => new
                    {
                        id = v.Id.Value.ToString(),
                        name = v.Name,
                        viewType = v.ViewType.ToString(),
                        scale = GetViewScale(v),
                        detailLevel = v.DetailLevel.ToString()
                    })
                };

                return JsonConvert.SerializeObject(result, Formatting.Indented);
            }
            catch (Exception ex)
            {
                return $"Error listing view templates: {ex.Message}";
            }
        }

        private ViewType? ParseViewType(string viewTypeStr)
        {
            if (string.IsNullOrEmpty(viewTypeStr))
                return null;

            // Normalize input
            var normalized = viewTypeStr.Trim().ToLowerInvariant();

            // Map common inputs to ViewType enum
            var mapping = new Dictionary<string, ViewType>(StringComparer.OrdinalIgnoreCase)
            {
                { "floorplan", ViewType.FloorPlan },
                { "floor plan", ViewType.FloorPlan },
                { "plan", ViewType.FloorPlan },
                { "ceilingplan", ViewType.CeilingPlan },
                { "ceiling plan", ViewType.CeilingPlan },
                { "rcp", ViewType.CeilingPlan },
                { "section", ViewType.Section },
                { "elevation", ViewType.Elevation },
                { "threed", ViewType.ThreeD },
                { "3d", ViewType.ThreeD },
                { "schedule", ViewType.Schedule },
                { "legend", ViewType.Legend },
                { "draftingview", ViewType.DraftingView },
                { "drafting", ViewType.DraftingView },
                { "detail", ViewType.Detail },
                { "areaplan", ViewType.AreaPlan },
                { "engineeringplan", ViewType.EngineeringPlan },
                { "sheet", ViewType.DrawingSheet },
                { "drawingsheet", ViewType.DrawingSheet },
                { "walkthrough", ViewType.Walkthrough },
                { "rendering", ViewType.Rendering }
            };

            if (mapping.TryGetValue(normalized, out ViewType result))
                return result;

            // Try direct enum parse
            if (Enum.TryParse<ViewType>(viewTypeStr, true, out ViewType parsed))
                return parsed;

            return null;
        }

        private string GetViewScale(View view)
        {
            try
            {
                if (view.ViewType == ViewType.Schedule || view.ViewType == ViewType.Legend)
                    return "N/A";

                int scale = view.Scale;
                return $"1:{scale}";
            }
            catch
            {
                return "N/A";
            }
        }

        private string GetAssociatedLevelName(View view)
        {
            try
            {
                if (view is ViewPlan viewPlan)
                {
                    Level level = _doc.GetElement(viewPlan.GenLevel.Id) as Level;
                    return level?.Name;
                }
                return null;
            }
            catch
            {
                return null;
            }
        }

        private string GetViewTemplateName(View view)
        {
            try
            {
                if (view.ViewTemplateId == ElementId.InvalidElementId)
                    return null;

                View template = _doc.GetElement(view.ViewTemplateId) as View;
                return template?.Name;
            }
            catch
            {
                return null;
            }
        }
    }
}
