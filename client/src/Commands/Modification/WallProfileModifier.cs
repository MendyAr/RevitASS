using Autodesk.Revit.DB;
using System;

namespace Structor.Commands.Modification
{
    /// <summary>
    /// Handles wall profile modifications including resetting Edit Profile changes.
    /// Edit Profile modifications are geometry-based (not elements) and require special handling.
    /// </summary>
    public class WallProfileModifier
    {
        private readonly Document _doc;

        public WallProfileModifier(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Reset a wall's profile to remove all Edit Profile modifications.
        /// This removes ALL geometric openings and reverts the wall to rectangular.
        /// </summary>
        /// <param name="wallIdStr">ID of the wall to reset</param>
        /// <returns>Result message</returns>
        public string ResetWallProfile(string wallIdStr)
        {
            try
            {
                // Validate input
                if (string.IsNullOrWhiteSpace(wallIdStr))
                    return "Error: Wall ID is required.";

                if (!long.TryParse(wallIdStr.Trim(), out long wallIdValue))
                    return $"Error: Invalid wall ID '{wallIdStr}' (not a number).";

                ElementId wallId = new ElementId(wallIdValue);
                Element element = _doc.GetElement(wallId);

                if (element == null)
                    return $"Error: Element with ID {wallIdStr} not found.";

                if (!(element is Wall wall))
                    return $"Error: Element {wallIdStr} is not a wall (it's a {element.Category?.Name ?? "unknown"}).";

                // Check if wall supports profile editing
                if (!wall.CanHaveProfileSketch())
                    return $"Error: Wall type '{wall.WallType?.Name ?? "unknown"}' does not support profile editing.\n" +
                           "Note: Curtain walls and some system wall types cannot have profiles.";

                // Check if wall has profile modifications
                ElementId sketchId = wall.SketchId;
                if (sketchId == null || sketchId == ElementId.InvalidElementId)
                    return $"Wall {wallIdStr} has no Edit Profile modifications to remove.\n" +
                           "The wall already has a standard rectangular profile.";

                // Get opening count before reset for reporting
                int openingCount = CountProfileOpenings(wall);

                // Reset the profile
                using (Transaction trans = new Transaction(_doc, "Reset Wall Profile"))
                {
                    trans.Start();

                    try
                    {
                        wall.RemoveProfileSketch();
                        trans.Commit();

                        return $"Successfully reset wall profile.\n\n" +
                               $"Wall ID: {wallIdStr}\n" +
                               $"Wall Type: {wall.WallType?.Name ?? "unknown"}\n" +
                               $"Profile Openings Removed: {openingCount}\n" +
                               $"Status: Wall reverted to rectangular profile.";
                    }
                    catch (Exception ex)
                    {
                        trans.RollBack();
                        return $"Error during profile reset: {ex.Message}";
                    }
                }
            }
            catch (Exception ex)
            {
                return $"Error resetting wall profile: {ex.Message}";
            }
        }

        /// <summary>
        /// Count the number of openings (interior loops) in a wall's profile.
        /// </summary>
        private int CountProfileOpenings(Wall wall)
        {
            try
            {
                ElementId sketchId = wall.SketchId;
                if (sketchId == null || sketchId == ElementId.InvalidElementId)
                    return 0;

                Sketch sketch = _doc.GetElement(sketchId) as Sketch;
                if (sketch == null)
                    return 0;

                CurveArrArray profile = sketch.Profile;
                // First loop is the exterior boundary, rest are interior openings
                return Math.Max(0, profile.Size - 1);
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// Check if a wall has Edit Profile modifications.
        /// </summary>
        /// <param name="wallIdStr">ID of the wall to check</param>
        /// <returns>Status message describing the wall's profile state</returns>
        public string CheckWallProfileStatus(string wallIdStr)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(wallIdStr))
                    return "Error: Wall ID is required.";

                if (!long.TryParse(wallIdStr.Trim(), out long wallIdValue))
                    return $"Error: Invalid wall ID '{wallIdStr}'";

                ElementId wallId = new ElementId(wallIdValue);
                Element element = _doc.GetElement(wallId);

                if (element == null)
                    return $"Error: Element with ID {wallIdStr} not found.";

                if (!(element is Wall wall))
                    return $"Error: Element {wallIdStr} is not a wall.";

                if (!wall.CanHaveProfileSketch())
                    return $"Wall {wallIdStr}: Does not support profile editing (wall type: {wall.WallType?.Name ?? "unknown"})";

                ElementId sketchId = wall.SketchId;
                bool hasProfile = sketchId != null && sketchId != ElementId.InvalidElementId;

                if (!hasProfile)
                    return $"Wall {wallIdStr}: No profile modifications (standard rectangular profile)";

                int openingCount = CountProfileOpenings(wall);

                return $"Wall {wallIdStr}: HAS EDIT PROFILE MODIFICATIONS\n" +
                       $"Wall Type: {wall.WallType?.Name ?? "unknown"}\n" +
                       $"Sketch ID: {sketchId.Value}\n" +
                       $"Profile Openings: {openingCount}\n" +
                       $"Action: Use resetWallProfile to remove all modifications";
            }
            catch (Exception ex)
            {
                return $"Error checking wall profile: {ex.Message}";
            }
        }
    }
}
