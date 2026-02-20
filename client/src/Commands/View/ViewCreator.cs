using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Newtonsoft.Json;
using Structor.Core.Abstractions;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Structor.Commands.View
{
    /// <summary>
    /// Creates new views in Revit: floor plans, ceiling plans, sections, elevations, 3D views, callouts, duplicates.
    /// </summary>
    public class ViewCreator
    {
        private readonly Document _doc;
        private readonly IElementCache _cache;

        public ViewCreator(Document doc, IElementCache cache)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        }

        /// <summary>
        /// Create a new floor plan view for a specified level.
        /// </summary>
        public string CreateFloorPlan(string levelName, string viewName = null, string viewTemplate = null)
        {
            try
            {
                Level level = _cache.FindLevel(levelName);
                if (level == null)
                    return $"Error: Level '{levelName}' not found. Available levels: {GetAvailableLevelNames()}";

                // Get floor plan view family type
                ViewFamilyType vft = GetViewFamilyType(ViewFamily.FloorPlan);
                if (vft == null)
                    return "Error: Floor Plan view family type not found in project.";

                using (Transaction trans = new Transaction(_doc, "Create Floor Plan"))
                {
                    trans.Start();

                    ViewPlan viewPlan = ViewPlan.Create(_doc, vft.Id, level.Id);
                    if (viewPlan == null)
                    {
                        trans.RollBack();
                        return "Error: Failed to create floor plan view.";
                    }

                    // Set custom name if provided
                    if (!string.IsNullOrEmpty(viewName))
                    {
                        try { viewPlan.Name = viewName; }
                        catch { /* Name might conflict, use default */ }
                    }

                    // Apply view template if provided
                    ApplyViewTemplate(viewPlan, viewTemplate);

                    trans.Commit();

                    return JsonConvert.SerializeObject(new
                    {
                        success = true,
                        viewId = viewPlan.Id.Value.ToString(),
                        viewName = viewPlan.Name,
                        levelName = level.Name,
                        viewType = "FloorPlan"
                    }, Formatting.Indented);
                }
            }
            catch (Exception ex)
            {
                return $"Error creating floor plan: {ex.Message}";
            }
        }

        /// <summary>
        /// Create a new ceiling plan (RCP) view for a specified level.
        /// </summary>
        public string CreateCeilingPlan(string levelName, string viewName = null, string viewTemplate = null)
        {
            try
            {
                Level level = _cache.FindLevel(levelName);
                if (level == null)
                    return $"Error: Level '{levelName}' not found. Available levels: {GetAvailableLevelNames()}";

                // Get ceiling plan view family type
                ViewFamilyType vft = GetViewFamilyType(ViewFamily.CeilingPlan);
                if (vft == null)
                    return "Error: Ceiling Plan view family type not found in project.";

                using (Transaction trans = new Transaction(_doc, "Create Ceiling Plan"))
                {
                    trans.Start();

                    ViewPlan viewPlan = ViewPlan.Create(_doc, vft.Id, level.Id);
                    if (viewPlan == null)
                    {
                        trans.RollBack();
                        return "Error: Failed to create ceiling plan view.";
                    }

                    // Set custom name if provided
                    if (!string.IsNullOrEmpty(viewName))
                    {
                        try { viewPlan.Name = viewName; }
                        catch { /* Name might conflict, use default */ }
                    }

                    // Apply view template if provided
                    ApplyViewTemplate(viewPlan, viewTemplate);

                    trans.Commit();

                    return JsonConvert.SerializeObject(new
                    {
                        success = true,
                        viewId = viewPlan.Id.Value.ToString(),
                        viewName = viewPlan.Name,
                        levelName = level.Name,
                        viewType = "CeilingPlan"
                    }, Formatting.Indented);
                }
            }
            catch (Exception ex)
            {
                return $"Error creating ceiling plan: {ex.Message}";
            }
        }

        /// <summary>
        /// Create a new section view.
        /// </summary>
        public string CreateSection(string startPoint, string endPoint, double bottomElevation = -100,
            double topElevation = 1000, double farClipOffset = 1000, string viewName = null, string viewTemplate = null)
        {
            try
            {
                // Parse start and end points (in cm)
                var start = ParsePoint2D(startPoint);
                var end = ParsePoint2D(endPoint);

                if (start == null || end == null)
                    return "Error: Invalid start or end point format. Use 'X,Y' format (e.g., '0,500').";

                // Convert cm to feet
                double cmToFeet = 1.0 / 30.48;
                double startX = start.Item1 * cmToFeet;
                double startY = start.Item2 * cmToFeet;
                double endX = end.Item1 * cmToFeet;
                double endY = end.Item2 * cmToFeet;
                double bottom = bottomElevation * cmToFeet;
                double top = topElevation * cmToFeet;
                double depth = farClipOffset * cmToFeet;

                // Get section view family type
                ViewFamilyType vft = GetViewFamilyType(ViewFamily.Section);
                if (vft == null)
                    return "Error: Section view family type not found in project.";

                using (Transaction trans = new Transaction(_doc, "Create Section"))
                {
                    trans.Start();

                    // Calculate section direction and bounding box
                    XYZ sectionDir = new XYZ(endX - startX, endY - startY, 0).Normalize();
                    XYZ upDir = XYZ.BasisZ;
                    XYZ viewDir = sectionDir.CrossProduct(upDir);

                    // Calculate section center
                    double sectionLength = Math.Sqrt(Math.Pow(endX - startX, 2) + Math.Pow(endY - startY, 2));
                    XYZ center = new XYZ((startX + endX) / 2, (startY + endY) / 2, (bottom + top) / 2);

                    // Create bounding box for section
                    BoundingBoxXYZ bb = new BoundingBoxXYZ();
                    bb.Min = new XYZ(-sectionLength / 2, bottom - center.Z, 0);
                    bb.Max = new XYZ(sectionLength / 2, top - center.Z, depth);

                    // Create transform for section orientation
                    Transform transform = Transform.Identity;
                    transform.Origin = center;
                    transform.BasisX = sectionDir;
                    transform.BasisY = upDir;
                    transform.BasisZ = viewDir;
                    bb.Transform = transform;

                    ViewSection section = ViewSection.CreateSection(_doc, vft.Id, bb);
                    if (section == null)
                    {
                        trans.RollBack();
                        return "Error: Failed to create section view.";
                    }

                    // Set custom name if provided
                    if (!string.IsNullOrEmpty(viewName))
                    {
                        try { section.Name = viewName; }
                        catch { /* Name might conflict */ }
                    }

                    // Apply view template if provided
                    ApplyViewTemplate(section, viewTemplate);

                    trans.Commit();

                    return JsonConvert.SerializeObject(new
                    {
                        success = true,
                        viewId = section.Id.Value.ToString(),
                        viewName = section.Name,
                        viewType = "Section",
                        sectionLine = new { start = startPoint, end = endPoint },
                        elevationRange = new { bottom = bottomElevation, top = topElevation }
                    }, Formatting.Indented);
                }
            }
            catch (Exception ex)
            {
                return $"Error creating section: {ex.Message}";
            }
        }

        /// <summary>
        /// Create a new elevation view.
        /// </summary>
        public string CreateElevation(string position, string direction, string viewName = null, string viewTemplate = null)
        {
            try
            {
                // Parse position (in cm)
                var pos = ParsePoint2D(position);
                if (pos == null)
                    return "Error: Invalid position format. Use 'X,Y' format (e.g., '500,500').";

                // Parse direction
                XYZ viewDirection = GetDirectionVector(direction);
                if (viewDirection == null)
                    return "Error: Invalid direction. Use North, South, East, or West.";

                // Convert cm to feet
                double cmToFeet = 1.0 / 30.48;
                XYZ markerPosition = new XYZ(pos.Item1 * cmToFeet, pos.Item2 * cmToFeet, 0);

                // Get elevation view family type
                ViewFamilyType vft = GetViewFamilyType(ViewFamily.Elevation);
                if (vft == null)
                    return "Error: Elevation view family type not found in project.";

                using (Transaction trans = new Transaction(_doc, "Create Elevation"))
                {
                    trans.Start();

                    // Create elevation marker
                    ElevationMarker marker = ElevationMarker.CreateElevationMarker(_doc, vft.Id, markerPosition, 100);
                    if (marker == null)
                    {
                        trans.RollBack();
                        return "Error: Failed to create elevation marker.";
                    }

                    // Determine which index to use based on direction
                    int elevIndex = GetElevationIndex(direction);

                    // Create the elevation view
                    ViewSection elevation = marker.CreateElevation(_doc, _doc.ActiveView.Id, elevIndex);
                    if (elevation == null)
                    {
                        trans.RollBack();
                        return "Error: Failed to create elevation view.";
                    }

                    // Set custom name if provided
                    if (!string.IsNullOrEmpty(viewName))
                    {
                        try { elevation.Name = viewName; }
                        catch { /* Name might conflict */ }
                    }

                    // Apply view template if provided
                    ApplyViewTemplate(elevation, viewTemplate);

                    trans.Commit();

                    return JsonConvert.SerializeObject(new
                    {
                        success = true,
                        viewId = elevation.Id.Value.ToString(),
                        viewName = elevation.Name,
                        viewType = "Elevation",
                        direction = direction,
                        markerPosition = position
                    }, Formatting.Indented);
                }
            }
            catch (Exception ex)
            {
                return $"Error creating elevation: {ex.Message}";
            }
        }

        /// <summary>
        /// Create a new 3D view (isometric or perspective).
        /// </summary>
        public string Create3DView(string viewType = "Isometric", string viewName = null,
            string cameraPosition = null, string targetPosition = null, string viewTemplate = null)
        {
            try
            {
                // Get 3D view family type
                ViewFamilyType vft = GetViewFamilyType(ViewFamily.ThreeDimensional);
                if (vft == null)
                    return "Error: 3D view family type not found in project.";

                using (Transaction trans = new Transaction(_doc, "Create 3D View"))
                {
                    trans.Start();

                    View3D view3D;

                    if (viewType.Equals("Perspective", StringComparison.OrdinalIgnoreCase))
                    {
                        // Parse camera and target positions
                        var camera = ParsePoint3D(cameraPosition);
                        var target = ParsePoint3D(targetPosition);

                        if (camera == null || target == null)
                            return "Error: Perspective view requires cameraPosition and targetPosition in 'X,Y,Z' format.";

                        double cmToFeet = 1.0 / 30.48;
                        XYZ cameraXYZ = new XYZ(camera.Item1 * cmToFeet, camera.Item2 * cmToFeet, camera.Item3 * cmToFeet);
                        XYZ targetXYZ = new XYZ(target.Item1 * cmToFeet, target.Item2 * cmToFeet, target.Item3 * cmToFeet);

                        view3D = View3D.CreatePerspective(_doc, vft.Id);
                        if (view3D != null)
                        {
                            view3D.SetOrientation(new ViewOrientation3D(cameraXYZ, XYZ.BasisZ, targetXYZ - cameraXYZ));
                        }
                    }
                    else
                    {
                        // Create isometric view
                        view3D = View3D.CreateIsometric(_doc, vft.Id);
                    }

                    if (view3D == null)
                    {
                        trans.RollBack();
                        return "Error: Failed to create 3D view.";
                    }

                    // Set custom name if provided
                    if (!string.IsNullOrEmpty(viewName))
                    {
                        try { view3D.Name = viewName; }
                        catch { /* Name might conflict */ }
                    }

                    // Apply view template if provided
                    ApplyViewTemplate(view3D, viewTemplate);

                    trans.Commit();

                    return JsonConvert.SerializeObject(new
                    {
                        success = true,
                        viewId = view3D.Id.Value.ToString(),
                        viewName = view3D.Name,
                        viewType = viewType.Equals("Perspective", StringComparison.OrdinalIgnoreCase) ? "Perspective" : "Isometric"
                    }, Formatting.Indented);
                }
            }
            catch (Exception ex)
            {
                return $"Error creating 3D view: {ex.Message}";
            }
        }

        /// <summary>
        /// Create a callout view from a parent view.
        /// </summary>
        public string CreateCallout(string parentViewName, string minPoint, string maxPoint,
            string viewName = null, string viewTemplate = null)
        {
            try
            {
                // Find parent view
                Autodesk.Revit.DB.View parentView = FindViewByName(parentViewName);
                if (parentView == null)
                    return $"Error: Parent view '{parentViewName}' not found.";

                // Parse min and max points (in cm)
                var min = ParsePoint2D(minPoint);
                var max = ParsePoint2D(maxPoint);

                if (min == null || max == null)
                    return "Error: Invalid minPoint or maxPoint format. Use 'X,Y' format.";

                double cmToFeet = 1.0 / 30.48;
                XYZ minXYZ = new XYZ(min.Item1 * cmToFeet, min.Item2 * cmToFeet, 0);
                XYZ maxXYZ = new XYZ(max.Item1 * cmToFeet, max.Item2 * cmToFeet, 0);

                // Get detail view family type for callout
                ViewFamilyType vft = GetViewFamilyType(ViewFamily.Detail);
                if (vft == null)
                    vft = GetViewFamilyType(ViewFamily.Section); // Fallback

                if (vft == null)
                    return "Error: No suitable view family type found for callout.";

                using (Transaction trans = new Transaction(_doc, "Create Callout"))
                {
                    trans.Start();

                    Autodesk.Revit.DB.View callout = ViewSection.CreateCallout(_doc, parentView.Id, vft.Id, minXYZ, maxXYZ);
                    if (callout == null)
                    {
                        trans.RollBack();
                        return "Error: Failed to create callout view.";
                    }

                    // Set custom name if provided
                    if (!string.IsNullOrEmpty(viewName))
                    {
                        try { callout.Name = viewName; }
                        catch { /* Name might conflict */ }
                    }

                    // Apply view template if provided
                    ApplyViewTemplate(callout, viewTemplate);

                    trans.Commit();

                    return JsonConvert.SerializeObject(new
                    {
                        success = true,
                        viewId = callout.Id.Value.ToString(),
                        viewName = callout.Name,
                        viewType = "Callout",
                        parentView = parentViewName
                    }, Formatting.Indented);
                }
            }
            catch (Exception ex)
            {
                return $"Error creating callout: {ex.Message}";
            }
        }

        /// <summary>
        /// Duplicate an existing view.
        /// </summary>
        public string DuplicateView(string viewName, string duplicateOption = "Duplicate", string newViewName = null)
        {
            try
            {
                // Find the view to duplicate
                Autodesk.Revit.DB.View sourceView = FindViewByName(viewName);
                if (sourceView == null)
                    return $"Error: View '{viewName}' not found.";

                // Parse duplicate option
                ViewDuplicateOption option;
                switch (duplicateOption?.ToLowerInvariant())
                {
                    case "withdetailing":
                        option = ViewDuplicateOption.WithDetailing;
                        break;
                    case "asdependent":
                        option = ViewDuplicateOption.AsDependent;
                        break;
                    case "duplicate":
                    default:
                        option = ViewDuplicateOption.Duplicate;
                        break;
                }

                using (Transaction trans = new Transaction(_doc, "Duplicate View"))
                {
                    trans.Start();

                    ElementId newViewId = sourceView.Duplicate(option);
                    if (newViewId == ElementId.InvalidElementId)
                    {
                        trans.RollBack();
                        return "Error: Failed to duplicate view.";
                    }

                    Autodesk.Revit.DB.View newView = _doc.GetElement(newViewId) as Autodesk.Revit.DB.View;

                    // Set custom name if provided
                    if (!string.IsNullOrEmpty(newViewName) && newView != null)
                    {
                        try { newView.Name = newViewName; }
                        catch { /* Name might conflict */ }
                    }

                    trans.Commit();

                    return JsonConvert.SerializeObject(new
                    {
                        success = true,
                        viewId = newViewId.Value.ToString(),
                        viewName = newView?.Name,
                        sourceViewName = viewName,
                        duplicateOption = duplicateOption
                    }, Formatting.Indented);
                }
            }
            catch (Exception ex)
            {
                return $"Error duplicating view: {ex.Message}";
            }
        }

        #region Helper Methods

        private ViewFamilyType GetViewFamilyType(ViewFamily family)
        {
            return new FilteredElementCollector(_doc)
                .OfClass(typeof(ViewFamilyType))
                .Cast<ViewFamilyType>()
                .FirstOrDefault(vft => vft.ViewFamily == family);
        }

        private Autodesk.Revit.DB.View FindViewByName(string name)
        {
            return new FilteredElementCollector(_doc)
                .OfClass(typeof(Autodesk.Revit.DB.View))
                .Cast<Autodesk.Revit.DB.View>()
                .FirstOrDefault(v => !v.IsTemplate &&
                    v.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        private void ApplyViewTemplate(Autodesk.Revit.DB.View view, string templateName)
        {
            if (string.IsNullOrEmpty(templateName))
                return;

            try
            {
                var template = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Autodesk.Revit.DB.View))
                    .Cast<Autodesk.Revit.DB.View>()
                    .FirstOrDefault(v => v.IsTemplate &&
                        v.Name.Equals(templateName, StringComparison.OrdinalIgnoreCase));

                if (template != null)
                {
                    view.ViewTemplateId = template.Id;
                }
            }
            catch { /* Template application failed, continue without it */ }
        }

        private Tuple<double, double> ParsePoint2D(string point)
        {
            if (string.IsNullOrEmpty(point))
                return null;

            var parts = point.Split(',');
            if (parts.Length != 2)
                return null;

            if (double.TryParse(parts[0].Trim(), out double x) &&
                double.TryParse(parts[1].Trim(), out double y))
            {
                return Tuple.Create(x, y);
            }

            return null;
        }

        private Tuple<double, double, double> ParsePoint3D(string point)
        {
            if (string.IsNullOrEmpty(point))
                return null;

            var parts = point.Split(',');
            if (parts.Length != 3)
                return null;

            if (double.TryParse(parts[0].Trim(), out double x) &&
                double.TryParse(parts[1].Trim(), out double y) &&
                double.TryParse(parts[2].Trim(), out double z))
            {
                return Tuple.Create(x, y, z);
            }

            return null;
        }

        private XYZ GetDirectionVector(string direction)
        {
            switch (direction?.ToLowerInvariant())
            {
                case "north": return XYZ.BasisY;
                case "south": return -XYZ.BasisY;
                case "east": return XYZ.BasisX;
                case "west": return -XYZ.BasisX;
                default: return null;
            }
        }

        private int GetElevationIndex(string direction)
        {
            // Elevation marker indices: 0=front, 1=right, 2=back, 3=left
            switch (direction?.ToLowerInvariant())
            {
                case "north": return 0;
                case "east": return 1;
                case "south": return 2;
                case "west": return 3;
                default: return 0;
            }
        }

        private string GetAvailableLevelNames()
        {
            try
            {
                var levels = _cache.Levels;
                if (levels == null || levels.Count == 0)
                    return "No levels found";

                return string.Join(", ", levels.OrderBy(l => l.Elevation).Select(l => l.Name));
            }
            catch
            {
                return "Unable to retrieve level names";
            }
        }

        #endregion
    }
}
