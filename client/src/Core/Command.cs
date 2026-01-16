using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Structor.Commands;
using Structor.Queries;

namespace Structor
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
                // Get the UIApplication and active document
                UIApplication uiApp = commandData.Application;
                UIDocument uidoc = uiApp.ActiveUIDocument;
                Document doc = uidoc.Document;

                // Get Autodesk account info for license validation
                var rvtApp = uiApp.Application;
                string autodeskId = null;
                string autodeskUsername = null;

                if (Autodesk.Revit.ApplicationServices.Application.IsLoggedIn)
                {
                    autodeskId = rvtApp.LoginUserId;
                    autodeskUsername = rvtApp.Username;
                }

                // Create query facade for all read operations
                QueryFacade queryFacade = new QueryFacade(doc, uidoc);

                // Create command handler for write operations
                RevitCommandHandler commandHandler = new RevitCommandHandler(uidoc);

                // Register the Idling event handler for fast command execution
                commandHandler.RegisterIdlingHandler(uiApp);

                // Create and open the chat window with query facade, command handler, and Autodesk info
                ChatWindow window = new ChatWindow(queryFacade, commandHandler, autodeskId, autodeskUsername);

                // Show() - Modeless window (allows working in Revit while chatting)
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
