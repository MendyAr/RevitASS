using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Structor
{
    /// <summary>
    /// External command to toggle the Structor chat dockable pane visibility.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class ToggleChatPaneCommand : IExternalCommand
    {
        public Result Execute(
            ExternalCommandData commandData,
            ref string message,
            ElementSet elements)
        {
            try
            {
                UIApplication uiApp = commandData.Application;
                DockablePane pane = uiApp.GetDockablePane(StructorApplication.ChatPaneId);

                if (pane == null)
                {
                    message = "Structor chat pane not found. Please restart Revit.";
                    return Result.Failed;
                }

                // Toggle visibility
                if (pane.IsShown())
                {
                    pane.Hide();
                }
                else
                {
                    pane.Show();
                }

                return Result.Succeeded;
            }
            catch (System.Exception ex)
            {
                message = $"Failed to toggle chat pane: {ex.Message}";
                return Result.Failed;
            }
        }
    }
}
