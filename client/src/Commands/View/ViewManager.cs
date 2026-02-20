using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json;
using Structor.Core.Abstractions;
using System;
using System.Linq;

namespace Structor.Commands.View
{
    /// <summary>
    /// Manages view operations: switch, rename, delete, templates, scale, detail level.
    /// </summary>
    public class ViewManager
    {
        private readonly UIDocument _uidoc;
        private readonly Document _doc;
        private readonly IElementCache _cache;

        public ViewManager(UIDocument uidoc, IElementCache cache)
        {
            _uidoc = uidoc ?? throw new ArgumentNullException(nameof(uidoc));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
            _doc = uidoc.Document;
        }

        /// <summary>
        /// Switch to (activate) a specific view.
        /// </summary>
        public string SwitchToView(string viewName = null, string viewId = null)
        {
            try
            {
                Autodesk.Revit.DB.View view = FindView(viewName, viewId);
                if (view == null)
                {
                    if (!string.IsNullOrEmpty(viewName))
                        return $"Error: View '{viewName}' not found.";
                    if (!string.IsNullOrEmpty(viewId))
                        return $"Error: View with ID '{viewId}' not found.";
                    return "Error: No view name or ID specified.";
                }

                // Check if view can be activated
                if (view.IsTemplate)
                    return $"Error: Cannot switch to view template '{view.Name}'. Templates cannot be opened.";

                // Switch to the view
                _uidoc.ActiveView = view;

                return JsonConvert.SerializeObject(new
                {
                    success = true,
                    viewId = view.Id.Value.ToString(),
                    viewName = view.Name,
                    viewType = view.ViewType.ToString(),
                    message = $"Switched to view '{view.Name}'"
                }, Formatting.Indented);
            }
            catch (Exception ex)
            {
                return $"Error switching to view: {ex.Message}";
            }
        }

        /// <summary>
        /// Rename a view.
        /// </summary>
        public string RenameView(string newName, string viewName = null, string viewId = null)
        {
            try
            {
                if (string.IsNullOrEmpty(newName))
                    return "Error: New name cannot be empty.";

                Autodesk.Revit.DB.View view = FindView(viewName, viewId);
                if (view == null)
                {
                    if (!string.IsNullOrEmpty(viewName))
                        return $"Error: View '{viewName}' not found.";
                    if (!string.IsNullOrEmpty(viewId))
                        return $"Error: View with ID '{viewId}' not found.";
                    return "Error: No view name or ID specified.";
                }

                string oldName = view.Name;

                using (Transaction trans = new Transaction(_doc, "Rename View"))
                {
                    trans.Start();

                    try
                    {
                        view.Name = newName;
                        trans.Commit();

                        return JsonConvert.SerializeObject(new
                        {
                            success = true,
                            viewId = view.Id.Value.ToString(),
                            oldName = oldName,
                            newName = view.Name,
                            message = $"Renamed view from '{oldName}' to '{view.Name}'"
                        }, Formatting.Indented);
                    }
                    catch (Autodesk.Revit.Exceptions.ArgumentException)
                    {
                        trans.RollBack();
                        return $"Error: A view with name '{newName}' already exists.";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error renaming view: {ex.Message}";
            }
        }

        /// <summary>
        /// Delete a view from the project.
        /// </summary>
        public string DeleteView(string viewName = null, string viewId = null)
        {
            try
            {
                Autodesk.Revit.DB.View view = FindView(viewName, viewId);
                if (view == null)
                {
                    if (!string.IsNullOrEmpty(viewName))
                        return $"Error: View '{viewName}' not found.";
                    if (!string.IsNullOrEmpty(viewId))
                        return $"Error: View with ID '{viewId}' not found.";
                    return "Error: No view name or ID specified.";
                }

                string deletedViewName = view.Name;
                ElementId deletedViewId = view.Id;

                // Check if this is the active view
                if (_uidoc.ActiveView.Id == view.Id)
                    return $"Error: Cannot delete the active view '{view.Name}'. Switch to another view first.";

                using (Transaction trans = new Transaction(_doc, "Delete View"))
                {
                    trans.Start();

                    try
                    {
                        _doc.Delete(view.Id);
                        trans.Commit();

                        return JsonConvert.SerializeObject(new
                        {
                            success = true,
                            deletedViewId = deletedViewId.Value.ToString(),
                            deletedViewName = deletedViewName,
                            message = $"Successfully deleted view '{deletedViewName}'"
                        }, Formatting.Indented);
                    }
                    catch (Autodesk.Revit.Exceptions.InvalidOperationException ex)
                    {
                        trans.RollBack();
                        return $"Error: Cannot delete view '{deletedViewName}'. It may be placed on a sheet or referenced by other elements. {ex.Message}";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error deleting view: {ex.Message}";
            }
        }

        /// <summary>
        /// Apply or remove a view template.
        /// </summary>
        public string ApplyViewTemplate(string templateName, string viewName = null, string viewId = null, bool removeTemplate = false)
        {
            try
            {
                Autodesk.Revit.DB.View view = FindView(viewName, viewId);
                if (view == null)
                {
                    // If no specific view provided, use active view
                    view = _uidoc.ActiveView;
                }

                if (view == null)
                    return "Error: No view specified and no active view found.";

                if (view.IsTemplate)
                    return $"Error: Cannot apply template to a view template.";

                using (Transaction trans = new Transaction(_doc, removeTemplate ? "Remove View Template" : "Apply View Template"))
                {
                    trans.Start();

                    if (removeTemplate)
                    {
                        view.ViewTemplateId = ElementId.InvalidElementId;
                        trans.Commit();

                        return JsonConvert.SerializeObject(new
                        {
                            success = true,
                            viewId = view.Id.Value.ToString(),
                            viewName = view.Name,
                            message = $"Removed view template from '{view.Name}'"
                        }, Formatting.Indented);
                    }
                    else
                    {
                        // Find the template
                        var template = new FilteredElementCollector(_doc)
                            .OfClass(typeof(Autodesk.Revit.DB.View))
                            .Cast<Autodesk.Revit.DB.View>()
                            .FirstOrDefault(v => v.IsTemplate &&
                                v.Name.Equals(templateName, StringComparison.OrdinalIgnoreCase));

                        if (template == null)
                        {
                            trans.RollBack();
                            return $"Error: View template '{templateName}' not found.";
                        }

                        view.ViewTemplateId = template.Id;
                        trans.Commit();

                        return JsonConvert.SerializeObject(new
                        {
                            success = true,
                            viewId = view.Id.Value.ToString(),
                            viewName = view.Name,
                            templateName = template.Name,
                            message = $"Applied template '{template.Name}' to view '{view.Name}'"
                        }, Formatting.Indented);
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error applying view template: {ex.Message}";
            }
        }

        /// <summary>
        /// Set the scale of a view.
        /// </summary>
        public string SetViewScale(int scale, string viewName = null, string viewId = null)
        {
            try
            {
                if (scale <= 0)
                    return "Error: Scale must be a positive integer (e.g., 100 for 1:100).";

                Autodesk.Revit.DB.View view = FindView(viewName, viewId);
                if (view == null)
                {
                    // If no specific view provided, use active view
                    view = _uidoc.ActiveView;
                }

                if (view == null)
                    return "Error: No view specified and no active view found.";

                // Check if view supports scale
                if (view.ViewType == ViewType.Schedule || view.ViewType == ViewType.Legend)
                    return $"Error: View '{view.Name}' does not support scale settings.";

                int oldScale = view.Scale;

                using (Transaction trans = new Transaction(_doc, "Set View Scale"))
                {
                    trans.Start();

                    try
                    {
                        view.Scale = scale;
                        trans.Commit();

                        return JsonConvert.SerializeObject(new
                        {
                            success = true,
                            viewId = view.Id.Value.ToString(),
                            viewName = view.Name,
                            oldScale = $"1:{oldScale}",
                            newScale = $"1:{scale}",
                            message = $"Changed scale of '{view.Name}' from 1:{oldScale} to 1:{scale}"
                        }, Formatting.Indented);
                    }
                    catch (Autodesk.Revit.Exceptions.ArgumentException)
                    {
                        trans.RollBack();
                        return $"Error: Scale value {scale} is not valid for this view type.";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error setting view scale: {ex.Message}";
            }
        }

        /// <summary>
        /// Set the detail level of a view.
        /// </summary>
        public string SetViewDetailLevel(string detailLevel, string viewName = null, string viewId = null)
        {
            try
            {
                // Parse detail level
                ViewDetailLevel level;
                switch (detailLevel?.ToLowerInvariant())
                {
                    case "coarse":
                    case "גס":
                        level = ViewDetailLevel.Coarse;
                        break;
                    case "medium":
                    case "בינוני":
                        level = ViewDetailLevel.Medium;
                        break;
                    case "fine":
                    case "עדין":
                        level = ViewDetailLevel.Fine;
                        break;
                    default:
                        return $"Error: Invalid detail level '{detailLevel}'. Use Coarse, Medium, or Fine.";
                }

                Autodesk.Revit.DB.View view = FindView(viewName, viewId);
                if (view == null)
                {
                    // If no specific view provided, use active view
                    view = _uidoc.ActiveView;
                }

                if (view == null)
                    return "Error: No view specified and no active view found.";

                ViewDetailLevel oldLevel = view.DetailLevel;

                using (Transaction trans = new Transaction(_doc, "Set View Detail Level"))
                {
                    trans.Start();

                    view.DetailLevel = level;
                    trans.Commit();

                    return JsonConvert.SerializeObject(new
                    {
                        success = true,
                        viewId = view.Id.Value.ToString(),
                        viewName = view.Name,
                        oldDetailLevel = oldLevel.ToString(),
                        newDetailLevel = level.ToString(),
                        message = $"Changed detail level of '{view.Name}' from {oldLevel} to {level}"
                    }, Formatting.Indented);
                }
            }
            catch (Exception ex)
            {
                return $"Error setting view detail level: {ex.Message}";
            }
        }

        #region Helper Methods

        private Autodesk.Revit.DB.View FindView(string viewName, string viewId)
        {
            // First try by ID
            if (!string.IsNullOrEmpty(viewId))
            {
                if (long.TryParse(viewId, out long idValue))
                {
                    ElementId elemId = new ElementId(idValue);
                    Element element = _doc.GetElement(elemId);
                    if (element is Autodesk.Revit.DB.View view)
                        return view;
                }
            }

            // Then try by name
            if (!string.IsNullOrEmpty(viewName))
            {
                var collector = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Autodesk.Revit.DB.View));

                return collector.Cast<Autodesk.Revit.DB.View>()
                    .FirstOrDefault(v => v.Name.Equals(viewName, StringComparison.OrdinalIgnoreCase) ||
                                        v.Name.Equals(viewName, StringComparison.InvariantCultureIgnoreCase));
            }

            return null;
        }

        #endregion
    }
}
