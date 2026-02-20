using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Structor.Queries.Views
{
    /// <summary>
    /// Provides detailed information about views.
    /// </summary>
    public class ViewDetailsProvider
    {
        private readonly Document _doc;
        private readonly UIDocument _uidoc;

        public ViewDetailsProvider(Document doc, UIDocument uidoc = null)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
            _uidoc = uidoc;
        }

        /// <summary>
        /// Get information about the currently active view.
        /// </summary>
        public string GetActiveView()
        {
            try
            {
                if (_uidoc == null)
                    return "Error: UIDocument not available. Cannot get active view.";

                View activeView = _uidoc.ActiveView;
                if (activeView == null)
                    return "Error: No active view found.";

                return GetViewDetails(activeView);
            }
            catch (Exception ex)
            {
                return $"Error getting active view: {ex.Message}";
            }
        }

        /// <summary>
        /// Get detailed properties of a specific view.
        /// </summary>
        public string GetViewProperties(string viewName = null, string viewId = null)
        {
            try
            {
                View view = FindView(viewName, viewId);
                if (view == null)
                {
                    if (!string.IsNullOrEmpty(viewName))
                        return $"Error: View '{viewName}' not found.";
                    if (!string.IsNullOrEmpty(viewId))
                        return $"Error: View with ID '{viewId}' not found.";
                    return "Error: No view name or ID specified.";
                }

                return GetViewDetails(view);
            }
            catch (Exception ex)
            {
                return $"Error getting view properties: {ex.Message}";
            }
        }

        private string GetViewDetails(View view)
        {
            var result = new
            {
                id = view.Id.Value.ToString(),
                name = view.Name,
                viewType = view.ViewType.ToString(),
                isTemplate = view.IsTemplate,
                scale = GetViewScale(view),
                scaleValue = GetViewScaleValue(view),
                detailLevel = view.DetailLevel.ToString(),
                displayStyle = GetDisplayStyle(view),
                levelName = GetAssociatedLevelName(view),
                levelId = GetAssociatedLevelId(view),
                phase = GetPhaseName(view),
                viewTemplate = GetViewTemplateInfo(view),
                cropBox = GetCropBoxInfo(view),
                viewRange = GetViewRangeInfo(view),
                parameters = GetViewParameters(view),
                appliedFilters = GetAppliedFilters(view)
            };

            return JsonConvert.SerializeObject(result, Formatting.Indented);
        }

        private View FindView(string viewName, string viewId)
        {
            // First try by ID
            if (!string.IsNullOrEmpty(viewId))
            {
                if (long.TryParse(viewId, out long idValue))
                {
                    ElementId elemId = new ElementId(idValue);
                    Element element = _doc.GetElement(elemId);
                    if (element is View view)
                        return view;
                }
            }

            // Then try by name
            if (!string.IsNullOrEmpty(viewName))
            {
                var collector = new FilteredElementCollector(_doc)
                    .OfClass(typeof(View));

                return collector.Cast<View>()
                    .FirstOrDefault(v => v.Name.Equals(viewName, StringComparison.OrdinalIgnoreCase) ||
                                        v.Name.Equals(viewName, StringComparison.InvariantCultureIgnoreCase));
            }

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

        private int? GetViewScaleValue(View view)
        {
            try
            {
                if (view.ViewType == ViewType.Schedule || view.ViewType == ViewType.Legend)
                    return null;

                return view.Scale;
            }
            catch
            {
                return null;
            }
        }

        private string GetDisplayStyle(View view)
        {
            try
            {
                return view.DisplayStyle.ToString();
            }
            catch
            {
                return "Unknown";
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

        private string GetAssociatedLevelId(View view)
        {
            try
            {
                if (view is ViewPlan viewPlan)
                {
                    return viewPlan.GenLevel?.Id?.Value.ToString();
                }
                return null;
            }
            catch
            {
                return null;
            }
        }

        private string GetPhaseName(View view)
        {
            try
            {
                Parameter phaseParam = view.get_Parameter(BuiltInParameter.VIEW_PHASE);
                if (phaseParam != null && phaseParam.HasValue)
                {
                    ElementId phaseId = phaseParam.AsElementId();
                    Phase phase = _doc.GetElement(phaseId) as Phase;
                    return phase?.Name;
                }
                return null;
            }
            catch
            {
                return null;
            }
        }

        private object GetViewTemplateInfo(View view)
        {
            try
            {
                if (view.ViewTemplateId == ElementId.InvalidElementId)
                    return new { hasTemplate = false };

                View template = _doc.GetElement(view.ViewTemplateId) as View;
                return new
                {
                    hasTemplate = true,
                    templateId = view.ViewTemplateId.Value.ToString(),
                    templateName = template?.Name
                };
            }
            catch
            {
                return new { hasTemplate = false };
            }
        }

        private object GetCropBoxInfo(View view)
        {
            try
            {
                bool cropActive = view.CropBoxActive;
                bool cropVisible = view.CropBoxVisible;

                if (!cropActive)
                {
                    return new
                    {
                        active = false,
                        visible = cropVisible
                    };
                }

                BoundingBoxXYZ cropBox = view.CropBox;
                if (cropBox == null)
                {
                    return new
                    {
                        active = cropActive,
                        visible = cropVisible
                    };
                }

                // Convert from feet to cm
                double feetToCm = 30.48;
                XYZ min = cropBox.Min;
                XYZ max = cropBox.Max;

                return new
                {
                    active = cropActive,
                    visible = cropVisible,
                    min = new { x = Math.Round(min.X * feetToCm, 2), y = Math.Round(min.Y * feetToCm, 2), z = Math.Round(min.Z * feetToCm, 2) },
                    max = new { x = Math.Round(max.X * feetToCm, 2), y = Math.Round(max.Y * feetToCm, 2), z = Math.Round(max.Z * feetToCm, 2) }
                };
            }
            catch
            {
                return new { active = false };
            }
        }

        private object GetViewRangeInfo(View view)
        {
            try
            {
                if (!(view is ViewPlan viewPlan))
                    return null;

                PlanViewRange viewRange = viewPlan.GetViewRange();
                if (viewRange == null)
                    return null;

                double feetToCm = 30.48;

                return new
                {
                    topClipPlane = Math.Round(viewRange.GetOffset(PlanViewPlane.TopClipPlane) * feetToCm, 2),
                    cutPlane = Math.Round(viewRange.GetOffset(PlanViewPlane.CutPlane) * feetToCm, 2),
                    bottomClipPlane = Math.Round(viewRange.GetOffset(PlanViewPlane.BottomClipPlane) * feetToCm, 2),
                    viewDepth = Math.Round(viewRange.GetOffset(PlanViewPlane.ViewDepthPlane) * feetToCm, 2)
                };
            }
            catch
            {
                return null;
            }
        }

        private Dictionary<string, object> GetViewParameters(View view)
        {
            try
            {
                var parameters = new Dictionary<string, object>();

                // Get common view parameters
                var paramList = new[]
                {
                    BuiltInParameter.VIEW_DESCRIPTION,
                    BuiltInParameter.VIEWER_VOLUME_OF_INTEREST_CROP,
                    BuiltInParameter.VIEW_DISCIPLINE,
                    BuiltInParameter.VIEW_PARTS_VISIBILITY
                };

                foreach (var bip in paramList)
                {
                    try
                    {
                        Parameter param = view.get_Parameter(bip);
                        if (param != null && param.HasValue)
                        {
                            string name = param.Definition.Name;
                            object value = GetParameterValue(param);
                            if (value != null)
                                parameters[name] = value;
                        }
                    }
                    catch { /* Skip parameters that can't be read */ }
                }

                return parameters;
            }
            catch
            {
                return new Dictionary<string, object>();
            }
        }

        private object GetParameterValue(Parameter param)
        {
            switch (param.StorageType)
            {
                case StorageType.String:
                    return param.AsString();
                case StorageType.Integer:
                    return param.AsInteger();
                case StorageType.Double:
                    return Math.Round(param.AsDouble() * 30.48, 2); // Convert feet to cm
                case StorageType.ElementId:
                    var elem = _doc.GetElement(param.AsElementId());
                    return elem?.Name;
                default:
                    return null;
            }
        }

        private List<object> GetAppliedFilters(View view)
        {
            try
            {
                var filters = new List<object>();
                var filterIds = view.GetFilters();

                foreach (ElementId filterId in filterIds)
                {
                    try
                    {
                        ParameterFilterElement filter = _doc.GetElement(filterId) as ParameterFilterElement;
                        if (filter != null)
                        {
                            bool isVisible = view.GetFilterVisibility(filterId);
                            filters.Add(new
                            {
                                id = filterId.Value.ToString(),
                                name = filter.Name,
                                isVisible = isVisible
                            });
                        }
                    }
                    catch { /* Skip filters that can't be read */ }
                }

                return filters;
            }
            catch
            {
                return new List<object>();
            }
        }
    }
}
