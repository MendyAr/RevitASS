using Autodesk.Revit.DB;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Structor.Commands.Creation
{
    /// <summary>
    /// Handles sheet creation operations in Revit
    /// </summary>
    public class SheetCreator
    {
        private readonly Document _doc;

        public SheetCreator(Document doc)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        }

        /// <summary>
        /// Creates a new view sheet with a title block
        /// </summary>
        /// <param name="sheetNumber">The sheet number (e.g., "A101")</param>
        /// <param name="sheetName">The sheet name/title</param>
        /// <param name="titleBlockName">Optional title block family name</param>
        /// <returns>Success or error message</returns>
        public string CreateSheet(string sheetNumber, string sheetName, string titleBlockName = null)
        {
            try
            {
                // Validate inputs
                if (string.IsNullOrWhiteSpace(sheetNumber))
                    return "Error: Sheet number is required.";

                if (string.IsNullOrWhiteSpace(sheetName))
                    return "Error: Sheet name is required.";

                // Check if sheet number already exists
                var existingSheet = new FilteredElementCollector(_doc)
                    .OfClass(typeof(ViewSheet))
                    .Cast<ViewSheet>()
                    .FirstOrDefault(s => s.SheetNumber.Equals(sheetNumber, StringComparison.OrdinalIgnoreCase));

                if (existingSheet != null)
                    return $"Error: Sheet number '{sheetNumber}' already exists.\n" +
                           $"Existing Sheet ID: {existingSheet.Id.Value}\n" +
                           $"Existing Sheet Name: {existingSheet.Name}";

                // Find title block
                ElementId titleBlockId = FindTitleBlock(titleBlockName, out string titleBlockInfo);

                if (titleBlockId == null || titleBlockId == ElementId.InvalidElementId)
                    return "Error: No title block found in project.\n" +
                           "Please load a title block family first (Insert > Load Family > Title Blocks).";

                using (Transaction trans = new Transaction(_doc, "Create Sheet"))
                {
                    trans.Start();

                    // Create the sheet
                    ViewSheet sheet = ViewSheet.Create(_doc, titleBlockId);
                    sheet.SheetNumber = sheetNumber;
                    sheet.Name = sheetName;

                    trans.Commit();

                    return $"Sheet created successfully.\n\n" +
                           $"Sheet Number: {sheetNumber}\n" +
                           $"Sheet Name: {sheetName}\n" +
                           $"Sheet ID: {sheet.Id.Value}\n" +
                           $"Title Block: {titleBlockInfo}\n\n" +
                           $"The sheet is now empty. Use placeViewOnSheet to add views.";
                }
            }
            catch (Autodesk.Revit.Exceptions.ArgumentException ex)
            {
                return $"Error: Invalid sheet parameters - {ex.Message}";
            }
            catch (Exception ex)
            {
                return $"Error creating sheet: {ex.Message}";
            }
        }

        /// <summary>
        /// Finds a title block by name or returns the first available
        /// </summary>
        private ElementId FindTitleBlock(string titleBlockName, out string titleBlockInfo)
        {
            var titleBlocks = new FilteredElementCollector(_doc)
                .OfCategory(BuiltInCategory.OST_TitleBlocks)
                .OfClass(typeof(FamilySymbol))
                .Cast<FamilySymbol>()
                .ToList();

            if (!titleBlocks.Any())
            {
                titleBlockInfo = "None";
                return ElementId.InvalidElementId;
            }

            FamilySymbol selectedTitleBlock = null;

            // If name specified, try to find matching
            if (!string.IsNullOrWhiteSpace(titleBlockName))
            {
                selectedTitleBlock = titleBlocks.FirstOrDefault(t =>
                    t.Name.IndexOf(titleBlockName, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    t.FamilyName.IndexOf(titleBlockName, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            // If no match found or no name specified, use first available
            if (selectedTitleBlock == null)
            {
                selectedTitleBlock = titleBlocks.First();
            }

            titleBlockInfo = $"{selectedTitleBlock.FamilyName}: {selectedTitleBlock.Name}";
            return selectedTitleBlock.Id;
        }

        /// <summary>
        /// Lists all available title blocks in the project
        /// </summary>
        public string ListTitleBlocks()
        {
            try
            {
                var titleBlocks = new FilteredElementCollector(_doc)
                    .OfCategory(BuiltInCategory.OST_TitleBlocks)
                    .OfClass(typeof(FamilySymbol))
                    .Cast<FamilySymbol>()
                    .ToList();

                if (!titleBlocks.Any())
                    return "No title blocks found in project.";

                var result = new List<string> { $"Found {titleBlocks.Count} title block(s):\n" };

                foreach (var tb in titleBlocks)
                {
                    result.Add($"  - {tb.FamilyName}: {tb.Name} (ID: {tb.Id.Value})");
                }

                return string.Join("\n", result);
            }
            catch (Exception ex)
            {
                return $"Error listing title blocks: {ex.Message}";
            }
        }
    }
}
