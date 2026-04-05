using System.Collections.Generic;

namespace Structor.Services.FunctionRouting
{
    /// <summary>
    /// Registry of all available functions and their types (query vs command)
    /// </summary>
    public static class FunctionRegistry
    {
        /// <summary>
        /// Query functions - read-only operations that can be executed directly
        /// </summary>
        private static readonly HashSet<string> QueryFunctions = new HashSet<string>
        {
            // Element finding
            "findElementsBetweenGrids",
            "findElementsByCategory",
            "findElementsByLevel",
            "getElementDetails",
            "findElementsByDimensions",

            // Element type listing
            "listAllWallTypes",
            "listAllDoorTypes",
            "listAllWindowTypes",
            "listAllFloorTypes",
            "listAllCeilingTypes",
            "listAllBeamTypes",
            "listAllColumnTypes",

            // Listing
            "listAllGrids",
            "listAllLevels",


            // Project info
            "getProjectStatistics",
            "getProjectContext",
            "getSelectedElementsContext",

            // Wall queries
            "getWallsByType",
            "getWallOpenings",
            "analyzeWallOpenings",
            "getOpeningsByType",
            "getWallsWithGeometry",
            "getOpeningLocations",

            // Floor queries
            "getFloorsByLevel",
            "analyzeFloorConnections",
            "analyzeSlopedFloors",
            "analyzeFloorOpenings",
            "getFloorOpenings",
            "findMultiLoopFloors",
            "findFloorElevationChanges",

            // Beam queries
            "findSlopedBeams",

            // Spatial analysis
            "calculateElementVolume",
            "findOverlappingElements",
            "measureDistanceBetweenElements",
            "findMultiLevelElements",
            "findDisconnectedElements",
            "findHangingColumns",

            // View queries
            "listViews",
            "listViewTemplates",
            "getActiveView",
            "getViewProperties"
        };

        /// <summary>
        /// Command functions - write operations that require Idling event execution
        /// </summary>
        private static readonly HashSet<string> CommandFunctions = new HashSet<string>
        {
            // Creation
            "createWall",
            "createDoor",
            "createWindow",
            "createFloor",
            "createRoom",
            "createColumn",
            "createBeam",
            "createCeiling",
            "createGrid",
            "createLevel",
            "createSheet",

            // Modification
            "modifyElementParameter",
            "moveElement",
            "rotateElement",
            "splitMultiLoopFloor",
            "copyElement",
            "copyElementToLevel",
            "resetWallProfile",

            // Deletion
            "deleteElement",
            "deleteElementsByFilter",
            "deleteElementsBetweenGrids",
            "deleteWallOpenings",

            // View visibility (category-level)
            "hideCategories",
            "showCategories",
            "isolateCategories",
            "resetView",

            // View visibility (element-level)
            "isolateElements",
            "hideElements",
            "showElements",
            "selectElements",

            // View creation
            "createFloorPlan",
            "createCeilingPlan",
            "createSection",
            "createElevation",
            "create3DView",
            "createCallout",
            "duplicateView",

            // View management
            "switchToView",
            "renameView",
            "deleteView",
            "applyViewTemplate",
            "setViewScale",
            "setViewDetailLevel",

            // View graphics (V/G overrides)
            "setCategoryOverrides",
            "setElementOverrides"
        };

        /// <summary>
        /// Checks if the function is a query (read-only) function
        /// </summary>
        public static bool IsQueryFunction(string functionName)
        {
            return QueryFunctions.Contains(functionName);
        }

        /// <summary>
        /// Checks if the function is a command (write) function
        /// </summary>
        public static bool IsCommandFunction(string functionName)
        {
            return CommandFunctions.Contains(functionName);
        }

        /// <summary>
        /// Gets all registered query function names
        /// </summary>
        public static IEnumerable<string> GetQueryFunctions()
        {
            return QueryFunctions;
        }

        /// <summary>
        /// Gets all registered command function names
        /// </summary>
        public static IEnumerable<string> GetCommandFunctions()
        {
            return CommandFunctions;
        }
    }
}
