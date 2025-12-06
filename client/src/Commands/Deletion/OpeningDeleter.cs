using Autodesk.Revit.DB;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Structor.Commands.Deletion
{
    /// <summary>
    /// Handles deletion of generic wall openings (void cuts) in Revit.
    /// Note: This works for Opening elements, NOT for Edit Profile modifications (which are geometry, not elements).
    /// </summary>
    public class OpeningDeleter
    {
        private readonly Document _doc;

        public OpeningDeleter(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Delete generic openings from a specific wall.
        /// </summary>
        /// <param name="wallIdStr">ID of the wall containing the openings</param>
        /// <param name="openingIdStrings">Optional: Specific opening IDs to delete. If null/empty, deletes ALL generic openings in the wall.</param>
        /// <returns>Result message with details of what was deleted</returns>
        public string DeleteWallOpenings(string wallIdStr, string[] openingIdStrings = null)
        {
            try
            {
                // Validate wall ID
                if (string.IsNullOrWhiteSpace(wallIdStr))
                    return "Error: Wall ID is required.";

                if (!long.TryParse(wallIdStr.Trim(), out long wallIdValue))
                    return $"Error: Invalid wall ID '{wallIdStr}' (not a number).";

                ElementId wallId = new ElementId(wallIdValue);
                Element wallElement = _doc.GetElement(wallId);

                if (wallElement == null)
                    return $"Error: Wall with ID {wallIdStr} not found.";

                if (!(wallElement is Wall wall))
                    return $"Error: Element {wallIdStr} is not a wall (it's a {wallElement.Category?.Name ?? "unknown"}).";

                // Collect openings to delete
                List<ElementId> openingsToDelete = new List<ElementId>();
                var results = new StringBuilder();

                if (openingIdStrings != null && openingIdStrings.Length > 0)
                {
                    // Delete specific openings by ID
                    foreach (string idStr in openingIdStrings)
                    {
                        if (string.IsNullOrWhiteSpace(idStr))
                            continue;

                        string trimmedId = idStr.Trim();

                        if (!long.TryParse(trimmedId, out long openingIdValue))
                        {
                            results.AppendLine($"  - {trimmedId}: Invalid ID (not a number)");
                            continue;
                        }

                        ElementId openingId = new ElementId(openingIdValue);
                        Element openingElement = _doc.GetElement(openingId);

                        if (openingElement == null)
                        {
                            results.AppendLine($"  - {trimmedId}: Element not found");
                            continue;
                        }

                        // Verify it's an Opening element
                        if (!(openingElement is Opening opening))
                        {
                            results.AppendLine($"  - {trimmedId}: Not an opening element (it's a {openingElement.Category?.Name ?? "unknown"})");
                            continue;
                        }

                        // Verify it belongs to this wall
                        if (opening.Host?.Id != wallId)
                        {
                            results.AppendLine($"  - {trimmedId}: Opening doesn't belong to wall {wallIdStr}");
                            continue;
                        }

                        openingsToDelete.Add(openingId);
                        results.AppendLine($"  - {trimmedId}: Marked for deletion");
                    }
                }
                else
                {
                    // Find ALL generic openings in this wall
                    var allOpenings = FindOpeningsInWall(wall);

                    if (allOpenings.Count == 0)
                    {
                        return $"No generic openings found in wall {wallIdStr}.\n\n" +
                               "Note: Doors and windows are not generic openings - use deleteElement for those.\n" +
                               "Edit Profile modifications cannot be deleted via API (they are geometry, not elements).";
                    }

                    foreach (var opening in allOpenings)
                    {
                        openingsToDelete.Add(opening.Id);
                        results.AppendLine($"  - {opening.Id.Value}: {GetOpeningDescription(opening)}");
                    }
                }

                if (openingsToDelete.Count == 0)
                {
                    return $"No valid openings found to delete.\n\nDetails:\n{results}";
                }

                // Delete the openings
                using (Transaction trans = new Transaction(_doc, "Delete Wall Openings"))
                {
                    trans.Start();

                    try
                    {
                        _doc.Delete(openingsToDelete);
                        trans.Commit();

                        return $"Successfully deleted {openingsToDelete.Count} opening(s) from wall {wallIdStr}.\n\n" +
                               $"Details:\n{results}";
                    }
                    catch (Exception ex)
                    {
                        trans.RollBack();
                        return $"Error during deletion: {ex.Message}";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error deleting wall openings: {ex.Message}";
            }
        }

        /// <summary>
        /// Find all Opening elements hosted by a specific wall.
        /// Uses both FindInserts and direct Opening class query for comprehensive detection.
        /// </summary>
        private List<Opening> FindOpeningsInWall(Wall wall)
        {
            var openings = new List<Opening>();
            var foundIds = new HashSet<long>();

            // Method 1: Use FindInserts to get all inserts in the wall
            // FindInserts(addRectOpenings, includeShadows, includeEmbeddedWalls, includeSharedEmbeddedInserts)
            try
            {
                IList<ElementId> insertIds = wall.FindInserts(true, false, false, false);

                foreach (ElementId insertId in insertIds)
                {
                    Element elem = _doc.GetElement(insertId);

                    // Only include Opening elements (not doors/windows which are FamilyInstances)
                    if (elem is Opening opening && !foundIds.Contains(insertId.Value))
                    {
                        openings.Add(opening);
                        foundIds.Add(insertId.Value);
                    }
                }
            }
            catch
            {
                // FindInserts may fail for some wall types, continue with other methods
            }

            // Method 2: Query Opening elements directly and filter by host
            try
            {
                var directOpenings = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Opening))
                    .Cast<Opening>()
                    .Where(o => o.Host?.Id == wall.Id && !foundIds.Contains(o.Id.Value))
                    .ToList();

                openings.AddRange(directOpenings);
            }
            catch
            {
                // Continue even if direct query fails
            }

            // Method 3: Query by specific opening categories
            try
            {
                // Straight wall rectangular openings
                var rectOpenings = new FilteredElementCollector(_doc)
                    .OfCategory(BuiltInCategory.OST_SWallRectOpening)
                    .WhereElementIsNotElementType()
                    .Cast<Opening>()
                    .Where(o => o.Host?.Id == wall.Id && !foundIds.Contains(o.Id.Value))
                    .ToList();

                openings.AddRange(rectOpenings);
            }
            catch
            {
                // Category may not exist in all projects
            }

            return openings;
        }

        /// <summary>
        /// Get a description of an opening for logging purposes.
        /// </summary>
        private string GetOpeningDescription(Opening opening)
        {
            try
            {
                if (opening.IsRectBoundary)
                {
                    var rect = opening.BoundaryRect;
                    if (rect != null && rect.Count >= 2)
                    {
                        double width = Math.Abs(rect[1].X - rect[0].X) * 304.8;  // feet to mm
                        double height = Math.Abs(rect[1].Z - rect[0].Z) * 304.8;
                        return $"Rectangular opening ({width:F0}x{height:F0}mm)";
                    }
                }
                return "Opening element";
            }
            catch
            {
                return "Opening element";
            }
        }
    }
}
