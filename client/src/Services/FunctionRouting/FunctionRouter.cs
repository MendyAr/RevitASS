using System;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Structor.Commands;
using Structor.Queries;

namespace Structor.Services.FunctionRouting
{
    /// <summary>
    /// Routes function calls to the appropriate handler (QueryFacade or CommandHandler)
    /// </summary>
    public class FunctionRouter
    {
        private readonly QueryFacade _queryFacade;
        private readonly RevitCommandHandler _commandHandler;

        public FunctionRouter(QueryFacade queryFacade, RevitCommandHandler commandHandler)
        {
            _queryFacade = queryFacade ?? throw new ArgumentNullException(nameof(queryFacade));
            _commandHandler = commandHandler ?? throw new ArgumentNullException(nameof(commandHandler));
        }

        /// <summary>
        /// Executes a function call and returns the result
        /// </summary>
        public async Task<string> ExecuteAsync(string functionName, JObject args)
        {
            try
            {
                // Check if it's a query function (read-only, can be executed directly)
                if (IsQueryFunction(functionName))
                {
                    return ExecuteQueryFunction(functionName, args);
                }

                // Check if it's a command function (write operation, needs Idling event)
                if (IsCommandFunction(functionName))
                {
                    return await _commandHandler.ExecuteCommandAsync(functionName, args);
                }

                return $"Error: Unknown function '{functionName}'";
            }
            catch (Exception ex)
            {
                return $"Error executing function '{functionName}': {ex.Message}";
            }
        }

        /// <summary>
        /// Determines if a function is a query (read-only) function
        /// </summary>
        public bool IsQueryFunction(string functionName)
        {
            return FunctionRegistry.IsQueryFunction(functionName);
        }

        /// <summary>
        /// Determines if a function is a command (write) function
        /// </summary>
        public bool IsCommandFunction(string functionName)
        {
            return FunctionRegistry.IsCommandFunction(functionName);
        }

        /// <summary>
        /// Executes a query function directly (read-only operations)
        /// </summary>
        private string ExecuteQueryFunction(string functionName, JObject args)
        {
            switch (functionName)
            {
                case "findElementsBetweenGrids":
                    return _queryFacade.FindElementsBetweenGrids(
                        args["gridName1"]?.ToString(),
                        args["gridName2"]?.ToString(),
                        args["levelName"]?.ToString(),
                        args["categoryName"]?.ToString()
                    );

                case "findElementsByCategory":
                    return _queryFacade.FindElementsByCategory(
                        args["categoryName"]?.ToString(),
                        args["levelName"]?.ToString(),
                        args["limit"]?.ToObject<int>() ?? 50
                    );

                case "findElementsByLevel":
                    return _queryFacade.FindElementsByLevel(
                        args["levelName"]?.ToString(),
                        args["categoryName"]?.ToString(),
                        args["limit"]?.ToObject<int>() ?? 50
                    );

                case "getElementDetails":
                    return _queryFacade.GetElementDetails(
                        args["elementId"]?.ToString()
                    );

                case "listAllGrids":
                    return _queryFacade.ListAllGrids();

                case "getFloorsByLevel":
                    return _queryFacade.GetFloorsByLevel(
                        args["levelName"]?.ToString(),
                        args["includeDetails"]?.ToObject<bool>() ?? true
                    );

                case "getWallsByType":
                    return _queryFacade.GetWallsByType(
                        args["wallFunction"]?.ToString() ?? "all",
                        args["levelName"]?.ToString(),
                        args["includeDetails"]?.ToObject<bool>() ?? true
                    );

                case "listAllLevels":
                    return _queryFacade.ListAllLevels();

                case "getProjectStatistics":
                    return _queryFacade.GetProjectStatistics(
                        args["includeByLevel"]?.ToObject<bool>() ?? false
                    );

                case "listAllWallTypes":
                    return _queryFacade.ListAllWallTypes();

                case "listAllDoorTypes":
                    return _queryFacade.ListAllDoorTypes();

                case "listAllWindowTypes":
                    return _queryFacade.ListAllWindowTypes();

                case "listAllFloorTypes":
                    return _queryFacade.ListAllFloorTypes();

                case "listAllCeilingTypes":
                    return _queryFacade.ListAllCeilingTypes();

                case "listAllBeamTypes":
                    return _queryFacade.ListAllBeamTypes();

                case "listAllColumnTypes":
                    return _queryFacade.ListAllColumnTypes();

                case "getProjectContext":
                    return _queryFacade.GetProjectContext();

                case "getSelectedElementsContext":
                    return _queryFacade.GetSelectedElementsContext();

                case "calculateElementVolume":
                    return _queryFacade.CalculateElementVolume(
                        args["categoryName"]?.ToString(),
                        args["levelName"]?.ToString(),
                        args["wallFunction"]?.ToString(),
                        args["includeDetails"]?.ToObject<bool>() ?? true
                    );

                case "findOverlappingElements":
                    return _queryFacade.FindOverlappingElements(
                        args["categoryName"]?.ToString(),
                        args["levelName"]?.ToString(),
                        args["tolerance"]?.ToObject<double>() ?? 10
                    );

                case "findElementsByDimensions":
                    return _queryFacade.FindElementsByDimensions(
                        args["categoryName"]?.ToString(),
                        args["minHeight"]?.ToObject<double?>(),
                        args["maxHeight"]?.ToObject<double?>(),
                        args["minWidth"]?.ToObject<double?>(),
                        args["maxWidth"]?.ToObject<double?>(),
                        args["levelName"]?.ToString(),
                        args["listElements"]?.ToObject<bool>() ?? true
                    );

                case "measureDistanceBetweenElements":
                    return _queryFacade.MeasureDistanceBetweenElements(
                        args["elementId1"]?.ToString(),
                        args["elementId2"]?.ToString(),
                        args["categoryName"]?.ToString(),
                        args["levelName"]?.ToString(),
                        args["analysisType"]?.ToString() ?? "statistics",
                        args["maxResults"]?.ToObject<int>() ?? 10
                    );

                case "findMultiLevelElements":
                    return _queryFacade.FindMultiLevelElements(
                        args["categoryName"]?.ToString(),
                        args["minLevelsSpanned"]?.ToObject<int>() ?? 2,
                        args["includeDetails"]?.ToObject<bool>() ?? true,
                        args["maxResults"]?.ToObject<int>() ?? 50
                    );

                case "findDisconnectedElements":
                    return _queryFacade.FindDisconnectedElements(
                        args["checkType"]?.ToString(),
                        args["levelName"]?.ToString(),
                        args["tolerance"]?.ToObject<double>() ?? 10,
                        args["includeDetails"]?.ToObject<bool>() ?? true,
                        args["maxResults"]?.ToObject<int>() ?? 50
                    );

                case "findHangingColumns":
                    return _queryFacade.FindHangingColumns(
                        args["levelName"]?.ToString(),
                        args["tolerance"]?.ToObject<double>() ?? 30,
                        args["includeDetails"]?.ToObject<bool>() ?? true,
                        args["maxResults"]?.ToObject<int>() ?? 50
                    );

                case "analyzeFloorConnections":
                    return _queryFacade.AnalyzeFloorConnections(
                        args["analysisType"]?.ToString(),
                        args["floorId"]?.ToString(),
                        args["levelName"]?.ToString(),
                        args["minConnections"]?.ToObject<int>() ?? 3,
                        args["tolerance"]?.ToObject<double>() ?? 15,
                        args["includeDetails"]?.ToObject<bool>() ?? true,
                        args["maxResults"]?.ToObject<int>() ?? 50
                    );

                case "getWallOpenings":
                    return _queryFacade.GetWallOpenings(
                        args["wallId"]?.ToString(),
                        args["includeDetails"]?.ToObject<bool>() ?? true
                    );

                case "analyzeWallOpenings":
                    return _queryFacade.AnalyzeWallOpenings(
                        args["levelName"]?.ToString(),
                        args["wallFunction"]?.ToString(),
                        args["includeDetails"]?.ToObject<bool>() ?? true
                    );

                case "getOpeningsByType":
                    return _queryFacade.GetOpeningsByType(
                        args["openingType"]?.ToString(),
                        args["levelName"]?.ToString(),
                        args["includeDetails"]?.ToObject<bool>() ?? true,
                        args["limit"]?.ToObject<int>() ?? 50
                    );

                case "analyzeSlopedFloors":
                    return _queryFacade.AnalyzeSlopedFloors(
                        args["levelName"]?.ToString(),
                        args["includeDetails"]?.ToObject<bool>() ?? true,
                        args["maxResults"]?.ToObject<int>() ?? 100
                    );

                case "analyzeFloorOpenings":
                    return _queryFacade.AnalyzeFloorOpenings(
                        args["levelName"]?.ToString(),
                        args["includeDetails"]?.ToObject<bool>() ?? true,
                        args["maxResults"]?.ToObject<int>() ?? 100
                    );

                case "getFloorOpenings":
                    return _queryFacade.GetFloorOpenings(
                        args["floorId"]?.ToString(),
                        args["includeDetails"]?.ToObject<bool>() ?? true
                    );

                case "findMultiLoopFloors":
                    return _queryFacade.FindMultiLoopFloors(
                        args["levelName"]?.ToString(),
                        args["includeDetails"]?.ToObject<bool>() ?? true,
                        args["maxResults"]?.ToObject<int>() ?? 50
                    );

                case "findFloorElevationChanges":
                    return _queryFacade.FindFloorElevationChanges(
                        args["levelName"]?.ToString(),
                        args["toleranceCm"]?.ToObject<double>() ?? 1,
                        args["includeDetails"]?.ToObject<bool>() ?? true,
                        args["maxResults"]?.ToObject<int>() ?? 50
                    );

                case "findSlopedBeams":
                    return _queryFacade.FindSlopedBeams(
                        args["levelName"]?.ToString(),
                        args["minSlopeAngle"]?.ToObject<double>() ?? 1.0,
                        args["includeDetails"]?.ToObject<bool>() ?? true,
                        args["maxResults"]?.ToObject<int>() ?? 100
                    );

                case "getWallsWithGeometry":
                    return _queryFacade.GetWallsWithGeometry(
                        args["levelName"]?.ToString(),
                        args["wallFunction"]?.ToString() ?? "all"
                    );

                case "getOpeningLocations":
                    return _queryFacade.GetOpeningLocations(
                        args["wallId"]?.ToString(),
                        args["levelName"]?.ToString()
                    );

                // View queries
                case "listViews":
                    return _queryFacade.ListViews(
                        args["viewType"]?.ToString(),
                        args["includeTemplates"]?.ToObject<bool>() ?? false,
                        args["limit"]?.ToObject<int>() ?? 100
                    );

                case "listViewTemplates":
                    return _queryFacade.ListViewTemplates(
                        args["viewType"]?.ToString()
                    );

                case "getActiveView":
                    return _queryFacade.GetActiveView();

                case "getViewProperties":
                    return _queryFacade.GetViewProperties(
                        args["viewName"]?.ToString(),
                        args["viewId"]?.ToString()
                    );

                default:
                    return $"Error: Unknown query function '{functionName}'";
            }
        }
    }
}
