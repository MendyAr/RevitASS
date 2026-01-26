using System;
using System.Reflection;
using System.Windows.Media.Imaging;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using Structor.Commands;
using Structor.Queries;

namespace Structor
{
    /// <summary>
    /// Main Revit application entry point. Creates ribbon tab and registers dockable pane.
    /// </summary>
    public class StructorApplication : IExternalApplication
    {
        // Static references for access across the application
        public static StructorApplication Instance { get; private set; }
        public static UIApplication UiApp { get; private set; }
        public static UIControlledApplication UiControlledApp { get; private set; }
        public static DockablePaneId ChatPaneId { get; private set; }

        // Unique GUID for the DockablePane (must be consistent across sessions)
        private static readonly Guid ChatPaneGuid = new Guid("A1B2C3D4-E5F6-7890-ABCD-EF1234567890");

        // Store references needed by ChatPage
        private static QueryFacade _queryFacade;
        private static RevitCommandHandler _commandHandler;
        private static ChatPage _chatPage;

        public Result OnStartup(UIControlledApplication application)
        {
            Instance = this;
            UiControlledApp = application;
            ChatPaneId = new DockablePaneId(ChatPaneGuid);

            try
            {
                // 1. Create Ribbon Tab and Panel
                CreateRibbonUI(application);

                // 2. Register DockablePane after application is fully initialized
                application.ControlledApplication.ApplicationInitialized += OnApplicationInitialized;

                // 3. Subscribe to view activated for document context updates
                application.ViewActivated += OnViewActivated;

                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Structor] OnStartup failed: {ex.Message}");
                return Result.Failed;
            }
        }

        public Result OnShutdown(UIControlledApplication application)
        {
            try
            {
                // Unsubscribe from events
                application.ControlledApplication.ApplicationInitialized -= OnApplicationInitialized;
                application.ViewActivated -= OnViewActivated;

                // Cleanup command handler
                _commandHandler?.UnregisterIdlingHandler();

                // Cleanup chat page
                _chatPage?.Cleanup();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Structor] OnShutdown error: {ex.Message}");
            }

            return Result.Succeeded;
        }

        private void OnApplicationInitialized(object sender, Autodesk.Revit.DB.Events.ApplicationInitializedEventArgs e)
        {
            try
            {
                // Create the ChatPage instance
                _chatPage = new ChatPage();

                // Register the DockablePane
                UiControlledApp.RegisterDockablePane(
                    ChatPaneId,
                    "Structor",
                    _chatPage
                );

                System.Diagnostics.Debug.WriteLine("[Structor] DockablePane registered successfully");
            }
            catch (Exception ex)
            {
                // Pane may already be registered from previous session
                System.Diagnostics.Debug.WriteLine($"[Structor] DockablePane registration: {ex.Message}");
            }
        }

        private void CreateRibbonUI(UIControlledApplication application)
        {
            string tabName = "Structor";
            string panelName = "AI Assistant";

            // Create custom Ribbon Tab
            try
            {
                application.CreateRibbonTab(tabName);
            }
            catch
            {
                // Tab may already exist from previous session
            }

            // Create Ribbon Panel within the tab
            RibbonPanel panel = application.CreateRibbonPanel(tabName, panelName);

            // Create Toggle Button for Chat Panel
            string assemblyPath = Assembly.GetExecutingAssembly().Location;

            PushButtonData toggleButtonData = new PushButtonData(
                "ToggleChatPane",
                "Chat\nPanel",
                assemblyPath,
                typeof(ToggleChatPaneCommand).FullName
            );

            toggleButtonData.ToolTip = "Toggle Structor AI Chat Panel";
            toggleButtonData.LongDescription = "Show or hide the Structor AI assistant dockable panel. " +
                "Use this panel to chat with AI about your Revit project, query elements, and execute commands.";

            // Set button icons
            var largeIcon = LoadEmbeddedIcon("Structor.Resources.chat_icon_32.png");
            var smallIcon = LoadEmbeddedIcon("Structor.Resources.chat_icon_16.png");

            if (largeIcon != null)
                toggleButtonData.LargeImage = largeIcon;
            if (smallIcon != null)
                toggleButtonData.Image = smallIcon;

            PushButton toggleButton = panel.AddItem(toggleButtonData) as PushButton;

            System.Diagnostics.Debug.WriteLine("[Structor] Ribbon UI created successfully");
        }

        private BitmapImage LoadEmbeddedIcon(string resourcePath)
        {
            try
            {
                var assembly = Assembly.GetExecutingAssembly();
                using (var stream = assembly.GetManifestResourceStream(resourcePath))
                {
                    if (stream == null)
                    {
                        System.Diagnostics.Debug.WriteLine($"[Structor] Icon not found: {resourcePath}");
                        return null;
                    }

                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.StreamSource = stream;
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    return bitmap;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Structor] Failed to load icon {resourcePath}: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Called when the active view changes - update context for ChatPage
        /// </summary>
        private void OnViewActivated(object sender, ViewActivatedEventArgs e)
        {
            if (e.Document == null)
                return;

            try
            {
                UiApp = sender as UIApplication;
                var uidoc = UiApp?.ActiveUIDocument;

                if (uidoc == null)
                    return;

                // Create or update facades for the current document
                _queryFacade = new QueryFacade(e.Document, uidoc);

                if (_commandHandler == null)
                {
                    _commandHandler = new RevitCommandHandler(uidoc);
                    _commandHandler.RegisterIdlingHandler(UiApp);
                }
                else
                {
                    // Update existing handler with new document
                    _commandHandler.UpdateDocument(uidoc);
                }

                // Get Autodesk account info
                string autodeskId = null;
                string autodeskUsername = null;
                var rvtApp = uidoc.Application.Application;
                if (Autodesk.Revit.ApplicationServices.Application.IsLoggedIn)
                {
                    autodeskId = rvtApp.LoginUserId;
                    autodeskUsername = rvtApp.Username;
                }

                // Notify ChatPage of document change
                _chatPage?.UpdateDocument(uidoc, _queryFacade, _commandHandler, autodeskId, autodeskUsername);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Structor] OnViewActivated error: {ex.Message}");
            }
        }

        // Static accessors for ChatPage and commands
        public static QueryFacade GetQueryFacade() => _queryFacade;
        public static RevitCommandHandler GetCommandHandler() => _commandHandler;
        public static ChatPage GetChatPage() => _chatPage;
    }
}
