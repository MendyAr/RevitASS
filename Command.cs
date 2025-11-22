using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace RevitGeminiChat
{
    [Transaction(TransactionMode.Manual)]
    [Regeneration(RegenerationOption.Manual)]
    public class OpenChatCommand : IExternalCommand
    {
        public Result Execute(
            ExternalCommandData commandData,
            ref string message,
            ElementSet elements)
        {
            try
            {
                // Get the active document
                UIDocument uidoc = commandData.Application.ActiveUIDocument;
                Document doc = uidoc.Document;

                // Create context provider with UIDocument for selection tracking
                RevitContextProvider contextProvider = new RevitContextProvider(doc, uidoc);

                // Create and open the chat window with context
                ChatWindow window = new ChatWindow(contextProvider);

                // Show() - Modeless window (allows working in Revit while chatting)
                // ShowDialog() - Modal window (locks Revit until chat is closed)
                window.Show();

                return Result.Succeeded;
            }
            catch (System.Exception ex)
            {
                message = ex.Message;
                return Result.Failed;
            }
        }
    }
}
