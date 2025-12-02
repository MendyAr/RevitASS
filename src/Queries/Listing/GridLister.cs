using System;
using System.Linq;
using System.Text;
using Autodesk.Revit.DB;

namespace Structor.Queries.Listing
{
    /// <summary>
    /// Provides methods for listing grids in the project
    /// </summary>
    public class GridLister
    {
        private readonly Document _doc;

        public GridLister(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Lists all available grids in the project
        /// </summary>
        public string ListAllGrids()
        {
            try
            {
                var grids = new FilteredElementCollector(_doc)
                    .OfClass(typeof(Grid))
                    .Cast<Grid>()
                    .OrderBy(g => g.Name)
                    .ToList();

                if (grids.Count == 0)
                {
                    return "No grids found in the project.";
                }

                var result = new StringBuilder();
                result.AppendLine($"Found {grids.Count} grids:");
                foreach (var grid in grids)
                {
                    result.AppendLine($"- {grid.Name} (ID: {grid.Id.Value})");
                }
                return result.ToString();
            }
            catch (Exception ex)
            {
                return $"Error listing grids: {ex.Message}";
            }
        }
    }
}
