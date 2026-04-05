using System;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Structor.Queries.Context;
using Structor.Queries.Elements;
using Structor.Queries.Listing;
using Structor.Queries.Walls;
using Structor.Queries.Floors;
using Structor.Queries.Beams;
using Structor.Queries.Spatial;
using Structor.Queries.Views;

namespace Structor.Queries
{
    /// <summary>
    /// Facade class that aggregates all query providers for simplified access
    /// </summary>
    public class QueryFacade
    {
        private readonly Document _doc;
        private readonly UIDocument _uidoc;

        // Context providers
        private ProjectContextProvider _projectContext;
        private ProjectStatisticsProvider _projectStatistics;

        // Element providers
        private ElementFinder _elementFinder;
        private ElementDetailsProvider _elementDetails;
        private ElementDimensionsProvider _elementDimensions;

        // Listing providers
        private GridLister _gridLister;
        private LevelLister _levelLister;
        private TypeLister _typeLister;

        // Wall analyzers
        private WallAnalyzer _wallAnalyzer;
        private WallOpeningsAnalyzer _wallOpenings;
        private WallGeometryProvider _wallGeometry;

        // Floor analyzers
        private FloorAnalyzer _floorAnalyzer;
        private FloorConnectionAnalyzer _floorConnections;
        private SlopedFloorAnalyzer _slopedFloorAnalyzer;
        private FloorOpeningsAnalyzer _floorOpeningsAnalyzer;

        // Beam analyzers
        private SlopedBeamAnalyzer _slopedBeamAnalyzer;

        // Spatial analyzers
        private VolumeCalculator _volumeCalculator;
        private DistanceCalculator _distanceCalculator;
        private OverlapDetector _overlapDetector;
        private DisconnectionDetector _disconnectionDetector;

        // View providers
        private ViewLister _viewLister;
        private ViewDetailsProvider _viewDetailsProvider;

        public QueryFacade(Document doc, UIDocument uidoc = null)
        {
            _doc = doc ?? throw new ArgumentNullException(nameof(doc));
            _uidoc = uidoc;
        }

        #region Context Providers

        public ProjectContextProvider ProjectContext =>
            _projectContext ??= new ProjectContextProvider(_doc, _uidoc);

        public ProjectStatisticsProvider ProjectStatistics =>
            _projectStatistics ??= new ProjectStatisticsProvider(_doc);

        #endregion

        #region Element Providers

        public ElementFinder ElementFinder =>
            _elementFinder ??= new ElementFinder(_doc);

        public ElementDetailsProvider ElementDetails =>
            _elementDetails ??= new ElementDetailsProvider(_doc);

        public ElementDimensionsProvider ElementDimensions =>
            _elementDimensions ??= new ElementDimensionsProvider(_doc);

        #endregion

        #region Listing Providers

        public GridLister GridLister =>
            _gridLister ??= new GridLister(_doc);

        public LevelLister LevelLister =>
            _levelLister ??= new LevelLister(_doc);

        public TypeLister TypeLister =>
            _typeLister ??= new TypeLister(_doc);

        #endregion

        #region Wall Analyzers

        public WallAnalyzer WallAnalyzer =>
            _wallAnalyzer ??= new WallAnalyzer(_doc);

        public WallOpeningsAnalyzer WallOpenings =>
            _wallOpenings ??= new WallOpeningsAnalyzer(_doc);

        public WallGeometryProvider WallGeometry =>
            _wallGeometry ??= new WallGeometryProvider(_doc);

        #endregion

        #region Floor Analyzers

        public FloorAnalyzer FloorAnalyzer =>
            _floorAnalyzer ??= new FloorAnalyzer(_doc);

        public FloorConnectionAnalyzer FloorConnections =>
            _floorConnections ??= new FloorConnectionAnalyzer(_doc);

        public SlopedFloorAnalyzer SlopedFloorAnalyzer =>
            _slopedFloorAnalyzer ??= new SlopedFloorAnalyzer(_doc);

        public FloorOpeningsAnalyzer FloorOpeningsAnalyzer =>
            _floorOpeningsAnalyzer ??= new FloorOpeningsAnalyzer(_doc);

        #endregion

        #region Beam Analyzers

        public SlopedBeamAnalyzer SlopedBeamAnalyzer =>
            _slopedBeamAnalyzer ??= new SlopedBeamAnalyzer(_doc);

        #endregion

        #region Spatial Analyzers

        public VolumeCalculator VolumeCalculator =>
            _volumeCalculator ??= new VolumeCalculator(_doc);

        public DistanceCalculator DistanceCalculator =>
            _distanceCalculator ??= new DistanceCalculator(_doc);

        public OverlapDetector OverlapDetector =>
            _overlapDetector ??= new OverlapDetector(_doc);

        public DisconnectionDetector DisconnectionDetector =>
            _disconnectionDetector ??= new DisconnectionDetector(_doc);

        #endregion

        #region View Providers

        public ViewLister ViewLister =>
            _viewLister ??= new ViewLister(_doc);

        public ViewDetailsProvider ViewDetailsProvider =>
            _viewDetailsProvider ??= new ViewDetailsProvider(_doc, _uidoc);

        #endregion

        #region Convenience Methods - Context

        /// <summary>
        /// Gets the project context information, including currently selected elements
        /// </summary>
        public string GetProjectContext() 
        {
            return ProjectContext.GetProjectContext();
        }

        /// <summary>
        /// Gets context for currently selected elements
        /// </summary>
        public string GetSelectedElementsContext() => ProjectContext.GetSelectedElementsContext();

        /// <summary>
        /// Gets internal info about the currently active view tab
        /// </summary>
        public string GetActiveViewContext() => ProjectContext.GetActiveViewContext();

        /// <summary>
        /// Gets the element mass counts for all major categories (mutates on element creation)
        /// </summary>
        public string GetElementMassCountsContext() => ProjectContext.GetElementMassCountsContext();

        /// <summary>
        /// Gets project statistics
        /// </summary>
        public string GetProjectStatistics(bool includeByLevel = false) =>
            ProjectStatistics.GetProjectStatistics(includeByLevel);

        #endregion

        #region Convenience Methods - Elements

        /// <summary>
        /// Finds elements between two grid lines
        /// </summary>
        public string FindElementsBetweenGrids(string gridName1, string gridName2, string levelName = null, string categoryName = null) =>
            ElementFinder.FindElementsBetweenGrids(gridName1, gridName2, levelName, categoryName);

        /// <summary>
        /// Finds elements by category
        /// </summary>
        public string FindElementsByCategory(string categoryName, string levelName = null, int limit = 50) =>
            ElementFinder.FindElementsByCategory(categoryName, levelName, limit);

        /// <summary>
        /// Finds elements by level
        /// </summary>
        public string FindElementsByLevel(string levelName, string categoryName = null, int limit = 50) =>
            ElementFinder.FindElementsByLevel(levelName, categoryName, limit);

        /// <summary>
        /// Gets details for a specific element
        /// </summary>
        public string GetElementDetails(string elementId) =>
            ElementDetails.GetElementDetails(elementId);

        /// <summary>
        /// Finds elements by dimensions
        /// </summary>
        public string FindElementsByDimensions(string categoryName, double? minHeightCm = null, double? maxHeightCm = null,
            double? minWidthCm = null, double? maxWidthCm = null, string levelName = null, bool listElements = true) =>
            ElementDimensions.FindElementsByDimensions(categoryName, minHeightCm, maxHeightCm, minWidthCm, maxWidthCm, levelName, listElements);

        #endregion

        #region Convenience Methods - Listing

        /// <summary>
        /// Lists all grids in the project
        /// </summary>
        public string ListAllGrids() => GridLister.ListAllGrids();

        /// <summary>
        /// Lists all levels in the project
        /// </summary>
        public string ListAllLevels() => LevelLister.ListAllLevels();

        /// <summary>
        /// Lists all wall types in the project
        /// </summary>
        public string ListAllWallTypes() => TypeLister.ListAllWallTypes();

        /// <summary>
        /// Lists all door types in the project
        /// </summary>
        public string ListAllDoorTypes() => TypeLister.ListAllDoorTypes();

        /// <summary>
        /// Lists all window types in the project
        /// </summary>
        public string ListAllWindowTypes() => TypeLister.ListAllWindowTypes();

        /// <summary>
        /// Lists all floor types in the project
        /// </summary>
        public string ListAllFloorTypes() => TypeLister.ListAllFloorTypes();

        /// <summary>
        /// Lists all ceiling types in the project
        /// </summary>
        public string ListAllCeilingTypes() => TypeLister.ListAllCeilingTypes();

        /// <summary>
        /// Lists all beam types in the project
        /// </summary>
        public string ListAllBeamTypes() => TypeLister.ListAllBeamTypes();

        /// <summary>
        /// Lists all column types in the project
        /// </summary>
        public string ListAllColumnTypes() => TypeLister.ListAllColumnTypes();

        #endregion

        #region Convenience Methods - Walls

        /// <summary>
        /// Gets walls by type (structural/architectural)
        /// </summary>
        public string GetWallsByType(string wallFunction, string levelName = null, bool includeDetails = true) =>
            WallAnalyzer.GetWallsByType(wallFunction, levelName, includeDetails);

        /// <summary>
        /// Gets openings in a specific wall
        /// </summary>
        public string GetWallOpenings(string wallId, bool includeDetails = true) =>
            WallOpenings.GetWallOpenings(wallId, includeDetails);

        /// <summary>
        /// Analyzes wall openings
        /// </summary>
        public string AnalyzeWallOpenings(string levelName = null, string wallFunction = null, bool includeDetails = true) =>
            WallOpenings.AnalyzeWallOpenings(levelName, wallFunction, includeDetails);

        /// <summary>
        /// Gets openings by type (door/window)
        /// </summary>
        public string GetOpeningsByType(string openingType, string levelName = null, bool includeDetails = true, int limit = 50) =>
            WallOpenings.GetOpeningsByType(openingType, levelName, includeDetails, limit);

        /// <summary>
        /// Gets walls with their geometry (positions as grid intersections).
        /// If levelName is null, returns walls from all levels grouped by level.
        /// </summary>
        public string GetWallsWithGeometry(string levelName = null, string wallFunction = "all") =>
            WallGeometry.GetWallsWithGeometry(levelName, wallFunction);

        /// <summary>
        /// Gets opening locations with XYZ coordinates for placing doors/windows at those locations.
        /// Returns JSON with center point of each opening (holes, voids) in walls.
        /// </summary>
        public string GetOpeningLocations(string wallId = null, string levelName = null) =>
            WallOpenings.GetOpeningLocations(wallId, levelName);

        #endregion

        #region Convenience Methods - Floors

        /// <summary>
        /// Gets floors by level
        /// </summary>
        public string GetFloorsByLevel(string levelName, bool includeDetails = true) =>
            FloorAnalyzer.GetFloorsByLevel(levelName, includeDetails);

        /// <summary>
        /// Analyzes floor connections
        /// </summary>
        public string AnalyzeFloorConnections(string analysisType, string floorId = null, string levelName = null,
            int minConnections = 3, double toleranceCm = 15, bool includeDetails = true, int maxResults = 50) =>
            FloorConnections.AnalyzeFloorConnections(analysisType, floorId, levelName, minConnections, toleranceCm, includeDetails, maxResults);

        /// <summary>
        /// Analyzes sloped floors (רצפות משופעות / מפלס בשיפוע)
        /// </summary>
        public string AnalyzeSlopedFloors(string levelName = null, bool includeDetails = true, int maxResults = 100) =>
            SlopedFloorAnalyzer.AnalyzeSlopedFloors(levelName, includeDetails, maxResults);

        /// <summary>
        /// Analyzes floor openings (רצפה עם פתחים) - rectangular openings, shaft openings, MEP penetrations
        /// </summary>
        public string AnalyzeFloorOpenings(string levelName = null, bool includeDetails = true, int maxResults = 100) =>
            FloorOpeningsAnalyzer.AnalyzeFloorOpenings(levelName, includeDetails, maxResults);

        /// <summary>
        /// Gets openings in a specific floor by ID
        /// </summary>
        public string GetFloorOpenings(string floorId, bool includeDetails = true) =>
            FloorOpeningsAnalyzer.GetFloorOpenings(floorId, includeDetails);

        /// <summary>
        /// Finds floors with multiple separate boundary loops (רצפות מרובות לולאות נפרדות)
        /// </summary>
        public string FindMultiLoopFloors(string levelName = null, bool includeDetails = true, int maxResults = 50) =>
            FloorOpeningsAnalyzer.FindMultiLoopFloors(levelName, includeDetails, maxResults);

        /// <summary>
        /// Finds elevation changes between floors on the same level (שינויי מפלסים באותו מפלס)
        /// </summary>
        public string FindFloorElevationChanges(string levelName = null, double toleranceCm = 1, bool includeDetails = true, int maxResults = 50) =>
            FloorAnalyzer.FindFloorElevationChanges(levelName, toleranceCm, includeDetails, maxResults);

        #endregion

        #region Convenience Methods - Beams

        /// <summary>
        /// Finds sloped beams (קורות משופעות) - beams where start and end points have different Z elevations
        /// </summary>
        public string FindSlopedBeams(string levelName = null, double minSlopeAngle = 1.0, bool includeDetails = true, int maxResults = 100) =>
            SlopedBeamAnalyzer.FindSlopedBeams(levelName, minSlopeAngle, includeDetails, maxResults);

        #endregion

        #region Convenience Methods - Spatial

        /// <summary>
        /// Calculates element volume
        /// </summary>
        public string CalculateElementVolume(string categoryName, string levelName = null, string wallFunction = null, bool includeDetails = true) =>
            VolumeCalculator.CalculateElementVolume(categoryName, levelName, wallFunction, includeDetails);

        /// <summary>
        /// Measures distance between elements
        /// </summary>
        public string MeasureDistanceBetweenElements(string elementId1 = null, string elementId2 = null,
            string categoryName = null, string levelName = null, string analysisType = "statistics", int maxResults = 10) =>
            DistanceCalculator.MeasureDistanceBetweenElements(elementId1, elementId2, categoryName, levelName, analysisType, maxResults);

        /// <summary>
        /// Finds overlapping elements
        /// </summary>
        public string FindOverlappingElements(string categoryName, string levelName = null, double toleranceMm = 10) =>
            OverlapDetector.FindOverlappingElements(categoryName, levelName, toleranceMm);

        /// <summary>
        /// Finds multi-level elements
        /// </summary>
        public string FindMultiLevelElements(string categoryName, int minLevelsSpanned = 2, bool includeDetails = true, int maxResults = 50) =>
            DisconnectionDetector.FindMultiLevelElements(categoryName, minLevelsSpanned, includeDetails, maxResults);

        /// <summary>
        /// Finds disconnected elements
        /// </summary>
        public string FindDisconnectedElements(string checkType, string levelName = null, double toleranceCm = 10, bool includeDetails = true, int maxResults = 50) =>
            DisconnectionDetector.FindDisconnectedElements(checkType, levelName, toleranceCm, includeDetails, maxResults);

        /// <summary>
        /// Finds hanging columns (עמודים תלויים) - columns on floors without structural support below
        /// </summary>
        public string FindHangingColumns(string levelName = null, double toleranceCm = 30, bool includeDetails = true, int maxResults = 50) =>
            DisconnectionDetector.FindHangingColumns(levelName, toleranceCm, includeDetails, maxResults);

        #endregion

        #region Convenience Methods - Views

        /// <summary>
        /// Lists all views in the project, optionally filtered by type
        /// </summary>
        public string ListViews(string viewType = null, bool includeTemplates = false, int limit = 100) =>
            ViewLister.ListViews(viewType, includeTemplates, limit);

        /// <summary>
        /// Lists all view templates in the project
        /// </summary>
        public string ListViewTemplates(string viewType = null) =>
            ViewLister.ListViewTemplates(viewType);

        /// <summary>
        /// Gets information about the currently active view
        /// </summary>
        public string GetActiveView() =>
            ViewDetailsProvider.GetActiveView();

        /// <summary>
        /// Gets detailed properties of a specific view
        /// </summary>
        public string GetViewProperties(string viewName = null, string viewId = null) =>
            ViewDetailsProvider.GetViewProperties(viewName, viewId);

        #endregion
    }
}
