using System;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;

namespace Structor.Queries.Listing
{
    /// <summary>
    /// Provides methods for listing levels in the project
    /// </summary>
    public class LevelLister
    {
        private readonly Document _doc;

        public LevelLister(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Lists all levels in the project with their elevations
        /// </summary>
        public string ListAllLevels()
        {
            try
            {
                var levels = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Level))
                    .Cast<Level>()
                    .OrderBy(l => l.Elevation)
                    .ToList();

                if (levels.Count == 0)
                {
                    return "No levels found in the project.";
                }

                var result = new StringBuilder();
                result.AppendLine($"=== LEVELS IN PROJECT ===");
                result.AppendLine($"Total Levels: {levels.Count}");
                result.AppendLine();

                foreach (var level in levels)
                {
                    double elevationMm = level.Elevation * 304.8;
                    double elevationM = elevationMm / 1000;
                    result.AppendLine($"• {level.Name}");
                    result.AppendLine($"  ID: {level.Id.Value}");
                    result.AppendLine($"  Elevation: {elevationMm:F0}mm ({elevationM:F2}m)");
                    result.AppendLine();
                }

                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error listing levels: {ex.Message}";
            }
        }
    }
}
