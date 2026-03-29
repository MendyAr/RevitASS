using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using Newtonsoft.Json.Linq;
using Structor.Core.Abstractions;
using Structor.Core.Cache;
using Structor.Queries;
using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;

namespace Structor.Commands
{
    /// <summary>
    /// Request for executing a command in Revit
    /// </summary>
    public class CommandRequest
    {
        public string FunctionName { get; set; }
        public JObject Arguments { get; set; }
        public TaskCompletionSource<string> TaskCompletion { get; set; }
    }

    /// <summary>
    /// Command handler using Idling event for faster execution.
    /// Idling event is called frequently when Revit is idle, making it much faster
    /// than ExternalEvent which requires explicit scheduling.
    /// </summary>
    public class RevitCommandHandler
    {
        private UIDocument _uidoc;
        private CommandFacade _facade;
        private IElementCache _cache;
        private readonly ConcurrentQueue<CommandRequest> _pendingRequests;
        private UIApplication _uiApp;
        private bool _isRegistered;

        public RevitCommandHandler(UIDocument uidoc)
        {
            _uidoc = uidoc ?? throw new ArgumentNullException(nameof(uidoc));
            _cache = new ElementCache(uidoc.Document);
            _facade = new CommandFacade(uidoc, _cache);
            _pendingRequests = new ConcurrentQueue<CommandRequest>();
            _isRegistered = false;
        }

        /// <summary>
        /// Update the document context when the active document changes.
        /// Used by DockablePane which persists across document switches.
        /// </summary>
        public void UpdateDocument(UIDocument uidoc)
        {
            if (uidoc == null) return;

            _uidoc = uidoc;
            _cache = new ElementCache(uidoc.Document);
            _facade = new CommandFacade(uidoc, _cache);
        }

        /// <summary>
        /// Register the Idling event handler with UIApplication
        /// </summary>
        public void RegisterIdlingHandler(UIApplication uiApp)
        {
            if (_isRegistered) return;

            _uiApp = uiApp;
            _uiApp.Idling += OnIdling;
            _isRegistered = true;
        }

        /// <summary>
        /// Unregister the Idling event handler
        /// </summary>
        public void UnregisterIdlingHandler()
        {
            if (!_isRegistered || _uiApp == null) return;

            _uiApp.Idling -= OnIdling;
            _isRegistered = false;
        }

        /// <summary>
        /// Execute a command asynchronously using the Idling event
        /// </summary>
        public Task<string> ExecuteCommandAsync(string functionName, JObject arguments)
        {
            var tcs = new TaskCompletionSource<string>();
            var request = new CommandRequest
            {
                FunctionName = functionName,
                Arguments = arguments,
                TaskCompletion = tcs
            };

            _pendingRequests.Enqueue(request);
            return tcs.Task;
        }

        /// <summary>
        /// Called by Revit when it's idle - process pending requests
        /// </summary>
        private void OnIdling(object sender, IdlingEventArgs e)
        {
            // Process one request per idle cycle to keep Revit responsive
            if (_pendingRequests.TryDequeue(out var request))
            {
                try
                {
                    string result = ExecuteRequest(request);
                    request.TaskCompletion.TrySetResult(result);
                }
                catch (Exception ex)
                {
                    request.TaskCompletion.TrySetResult($"Error: {ex.Message}");
                }

                // If more requests are pending, ask Revit to call Idling again immediately
                if (_pendingRequests.Count > 0)
                {
                    e.SetRaiseWithoutDelay();
                }
            }
        }

        /// <summary>
        /// Execute a single command request
        /// </summary>
        private string ExecuteRequest(CommandRequest request)
        {
            var args = request.Arguments;

            switch (request.FunctionName)
            {
                case "createWall":
                    return _facade.CreateWall(
                        args["gridStart"]?.ToString(),
                        args["gridEnd"]?.ToString(),
                        args["levelName"]?.ToString(),
                        args["height"]?.ToObject<double?>(),
                        args["baseLevelName"]?.ToString(),
                        args["topLevelName"]?.ToString(),
                        args["wallType"]?.ToString(),
                        args["startPoint"]?.ToString(),
                        args["endPoint"]?.ToString()
                    );

                case "modifyElementParameter":
                    return _facade.ModifyElementParameter(
                        args["elementId"]?.ToString(),
                        args["parameterName"]?.ToString(),
                        args["newValue"]?.ToString()
                    );

                case "deleteElement":
                    return _facade.DeleteElement(
                        args["elementId"]?.ToString()
                    );

                case "moveElement":
                    return _facade.MoveElement(
                        args["elementId"]?.ToString(),
                        args["deltaX"]?.ToObject<double>() ?? 0,
                        args["deltaY"]?.ToObject<double>() ?? 0,
                        args["deltaZ"]?.ToObject<double>() ?? 0
                    );

                case "splitMultiLoopFloor":
                    return _facade.SplitMultiLoopFloor(
                        args["floorId"]?.ToString()
                    );

                case "createDoor":
                    return _facade.CreateDoor(
                        args["wallId"]?.ToString(),
                        args["positionAlongWall"]?.ToObject<double>() ?? 0,
                        args["levelName"]?.ToString(),
                        args["doorType"]?.ToString()
                    );

                case "createWindow":
                    return _facade.CreateWindow(
                        args["wallId"]?.ToString(),
                        args["positionAlongWall"]?.ToObject<double>() ?? 0,
                        args["sillHeight"]?.ToObject<double>() ?? 900,
                        args["levelName"]?.ToString(),
                        args["windowType"]?.ToString()
                    );

                case "createFloor":
                    return _facade.CreateFloor(
                        args["levelName"]?.ToString(),
                        args["boundaryPoints"]?.ToString(),
                        args["floorType"]?.ToString()
                    );

                case "createRoom":
                    return _facade.CreateRoom(
                        args["levelName"]?.ToString(),
                        args["x"]?.ToObject<double>() ?? 0,
                        args["y"]?.ToObject<double>() ?? 0,
                        args["roomName"]?.ToString(),
                        args["roomNumber"]?.ToString()
                    );

                case "deleteElementsByFilter":
                    return _facade.DeleteElementsByFilter(
                        args["categoryName"]?.ToString(),
                        args["levelName"]?.ToString(),
                        args["wallFunction"]?.ToString(),
                        args["dryRun"]?.ToObject<bool>() ?? true
                    );

                case "createColumn":
                    return _facade.CreateColumn(
                        args["gridX"]?.ToString(),
                        args["gridY"]?.ToString(),
                        args["baseLevelName"]?.ToString(),
                        args["topLevelName"]?.ToString(),
                        args["columnType"]?.ToString()
                    );

                case "createBeam":
                    return _facade.CreateBeam(
                        args["startGridX"]?.ToString(),
                        args["startGridY"]?.ToString(),
                        args["endGridX"]?.ToString(),
                        args["endGridY"]?.ToString(),
                        args["levelName"]?.ToString(),
                        args["beamType"]?.ToString()
                    );

                case "createCeiling":
                    return _facade.CreateCeiling(
                        args["levelName"]?.ToString(),
                        args["boundaryPoints"]?.ToString(),
                        args["ceilingType"]?.ToString(),
                        args["heightOffset"]?.ToObject<double>() ?? 2700
                    );

                case "createGrid":
                    return _facade.CreateGrid(
                        args["gridName"]?.ToString(),
                        args["startX"]?.ToObject<double>() ?? 0,
                        args["startY"]?.ToObject<double>() ?? 0,
                        args["endX"]?.ToObject<double>() ?? 0,
                        args["endY"]?.ToObject<double>() ?? 0
                    );

                case "createLevel":
                    return _facade.CreateLevel(
                        args["levelName"]?.ToString(),
                        args["elevation"]?.ToObject<double>() ?? 0
                    );

                case "deleteElementsBetweenGrids":
                    return _facade.DeleteElementsBetweenGrids(
                        args["gridName1"]?.ToString(),
                        args["gridName2"]?.ToString(),
                        args["categoryName"]?.ToString(),
                        args["levelName"]?.ToString(),
                        args["dryRun"]?.ToObject<bool>() ?? true
                    );

                case "deleteWallOpenings":
                    return _facade.DeleteWallOpenings(
                        args["wallId"]?.ToString(),
                        args["openingIds"]?.ToObject<string[]>()
                    );

                case "copyElement":
                    return _facade.CopyElement(
                        args["elementId"]?.ToString(),
                        args["deltaX"]?.ToObject<double>() ?? 0,
                        args["deltaY"]?.ToObject<double>() ?? 0,
                        args["deltaZ"]?.ToObject<double>() ?? 0
                    );

                case "copyElementToLevel":
                    return _facade.CopyElementToLevel(
                        args["elementId"]?.ToString(),
                        args["targetLevelName"]?.ToString()
                    );

                case "rotateElement":
                    return _facade.RotateElement(
                        args["elementId"]?.ToString(),
                        args["angle"]?.ToObject<double>() ?? 0
                    );

                case "getWallOpenings":
                    var queryFacade = new QueryFacade(_uidoc.Document, _uidoc);
                    return queryFacade.GetWallOpenings(
                        args["wallId"]?.ToString(),
                        args["includeDetails"]?.ToObject<bool>() ?? true
                    );

                case "analyzeWallOpenings":
                    queryFacade = new QueryFacade(_uidoc.Document, _uidoc);
                    return queryFacade.AnalyzeWallOpenings(
                        args["levelName"]?.ToString(),
                        args["wallFunction"]?.ToString(),
                        args["includeDetails"]?.ToObject<bool>() ?? true
                    );

                case "getOpeningsByType":
                    queryFacade = new QueryFacade(_uidoc.Document, _uidoc);
                    return queryFacade.GetOpeningsByType(
                        args["openingType"]?.ToString(),
                        args["levelName"]?.ToString(),
                        args["includeDetails"]?.ToObject<bool>() ?? true,
                        args["limit"]?.ToObject<int>() ?? 50
                    );

                // View visibility commands
                case "hideCategories":
                    return _facade.HideCategories(
                        args["categoryNames"]?.ToObject<string[]>() ?? new string[0],
                        args["levelName"]?.ToString()
                    );

                case "showCategories":
                    return _facade.ShowCategories(
                        args["categoryNames"]?.ToObject<string[]>() ?? new string[0],
                        args["levelName"]?.ToString()
                    );

                case "isolateCategories":
                    return _facade.IsolateCategories(
                        args["categoryNames"]?.ToObject<string[]>() ?? new string[0],
                        args["levelName"]?.ToString()
                    );

                case "resetView":
                    return _facade.ResetView();

                // Element-level visibility commands
                case "isolateElements":
                    return _facade.IsolateElements(
                        args["elementIds"]?.ToObject<string[]>() ?? new string[0]
                    );

                case "hideElements":
                    return _facade.HideElementsByIds(
                        args["elementIds"]?.ToObject<string[]>() ?? new string[0]
                    );

                case "showElements":
                    return _facade.ShowElementsByIds(
                        args["elementIds"]?.ToObject<string[]>() ?? new string[0]
                    );

                case "selectElements":
                    return _facade.SelectElements(
                        args["elementIds"]?.ToObject<string[]>() ?? new string[0],
                        args["clearExisting"]?.ToObject<bool>() ?? true
                    );

                // Wall profile commands
                case "resetWallProfile":
                    return _facade.ResetWallProfile(
                        args["wallId"]?.ToString()
                    );

                // Sheet creation commands
                case "createSheet":
                    return _facade.CreateSheet(
                        args["sheetNumber"]?.ToString(),
                        args["sheetName"]?.ToString(),
                        args["titleBlockName"]?.ToString()
                    );

                // View creation commands
                case "createFloorPlan":
                    return _facade.CreateFloorPlan(
                        args["levelName"]?.ToString(),
                        args["viewName"]?.ToString(),
                        args["viewTemplate"]?.ToString()
                    );

                case "createCeilingPlan":
                    return _facade.CreateCeilingPlan(
                        args["levelName"]?.ToString(),
                        args["viewName"]?.ToString(),
                        args["viewTemplate"]?.ToString()
                    );

                case "createSection":
                    return _facade.CreateSection(
                        args["startPoint"]?.ToString(),
                        args["endPoint"]?.ToString(),
                        args["bottomElevation"]?.ToObject<double>() ?? -100,
                        args["topElevation"]?.ToObject<double>() ?? 1000,
                        args["farClipOffset"]?.ToObject<double>() ?? 1000,
                        args["viewName"]?.ToString(),
                        args["viewTemplate"]?.ToString()
                    );

                case "createElevation":
                    return _facade.CreateElevation(
                        args["position"]?.ToString(),
                        args["direction"]?.ToString(),
                        args["viewName"]?.ToString(),
                        args["viewTemplate"]?.ToString()
                    );

                case "create3DView":
                    return _facade.Create3DView(
                        args["viewType"]?.ToString() ?? "Isometric",
                        args["viewName"]?.ToString(),
                        args["cameraPosition"]?.ToString(),
                        args["targetPosition"]?.ToString(),
                        args["viewTemplate"]?.ToString()
                    );

                case "createCallout":
                    return _facade.CreateCallout(
                        args["parentViewName"]?.ToString(),
                        args["minPoint"]?.ToString(),
                        args["maxPoint"]?.ToString(),
                        args["viewName"]?.ToString(),
                        args["viewTemplate"]?.ToString()
                    );

                case "duplicateView":
                    return _facade.DuplicateView(
                        args["viewName"]?.ToString(),
                        args["duplicateOption"]?.ToString() ?? "Duplicate",
                        args["newViewName"]?.ToString()
                    );

                // View management commands
                case "switchToView":
                    return _facade.SwitchToView(
                        args["viewName"]?.ToString(),
                        args["viewId"]?.ToString()
                    );

                case "renameView":
                    return _facade.RenameView(
                        args["newName"]?.ToString(),
                        args["viewName"]?.ToString(),
                        args["viewId"]?.ToString()
                    );

                case "deleteView":
                    return _facade.DeleteView(
                        args["viewName"]?.ToString(),
                        args["viewId"]?.ToString()
                    );

                case "applyViewTemplate":
                    return _facade.ApplyViewTemplate(
                        args["templateName"]?.ToString(),
                        args["viewName"]?.ToString(),
                        args["viewId"]?.ToString(),
                        args["removeTemplate"]?.ToObject<bool>() ?? false
                    );

                case "setViewScale":
                    return _facade.SetViewScale(
                        args["scale"]?.ToObject<int>() ?? 100,
                        args["viewName"]?.ToString(),
                        args["viewId"]?.ToString()
                    );

                case "setViewDetailLevel":
                    return _facade.SetViewDetailLevel(
                        args["detailLevel"]?.ToString(),
                        args["viewName"]?.ToString(),
                        args["viewId"]?.ToString()
                    );

                // View graphics commands (V/G overrides)
                case "setCategoryOverrides":
                    return _facade.SetCategoryOverrides(
                        args["categoryName"]?.ToString(),
                        args["projectionLineColor"]?.ToString(),
                        args["projectionLineWeight"]?.ToObject<int?>(),
                        args["projectionLinePattern"]?.ToString(),
                        args["surfaceForegroundColor"]?.ToString(),
                        args["surfaceBackgroundColor"]?.ToString(),
                        args["surfaceTransparency"]?.ToObject<int?>(),
                        args["cutLineColor"]?.ToString(),
                        args["cutLineWeight"]?.ToObject<int?>(),
                        args["halftone"]?.ToObject<bool?>(),
                        args["visible"]?.ToObject<bool?>(),
                        args["viewName"]?.ToString()
                    );

                case "setElementOverrides":
                    return _facade.SetElementOverrides(
                        args["elementIds"]?.ToObject<string[]>() ?? new string[0],
                        args["projectionLineColor"]?.ToString(),
                        args["projectionLineWeight"]?.ToObject<int?>(),
                        args["surfaceForegroundColor"]?.ToString(),
                        args["surfaceBackgroundColor"]?.ToString(),
                        args["surfaceTransparency"]?.ToObject<int?>(),
                        args["halftone"]?.ToObject<bool?>(),
                        args["clearOverrides"]?.ToObject<bool>() ?? false,
                        args["viewName"]?.ToString()
                    );

                default:
                    return $"Error: Unknown command '{request.FunctionName}'";
            }
        }
    }
}
