using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Structor.Commands.Creation;
using Structor.Commands.Deletion;
using Structor.Commands.Modification;
using Structor.Commands.View;
using Structor.Core.Abstractions;
using System;

namespace Structor.Commands
{
    /// <summary>
    /// Facade that aggregates all command operations for creating, modifying, and deleting Revit elements.
    /// Provides a single entry point for all write operations in the plugin.
    /// </summary>
    public class CommandFacade
    {
        private readonly Document _doc;
        private readonly UIDocument _uidoc;
        private readonly IElementCache _cache;

        // Creators
        private readonly WallCreator _wallCreator;
        private readonly OpeningCreator _openingCreator;
        private readonly FloorCeilingCreator _floorCeilingCreator;
        private readonly StructuralCreator _structuralCreator;
        private readonly GridLevelCreator _gridLevelCreator;
        private readonly RoomCreator _roomCreator;
        private readonly SheetCreator _sheetCreator;

        // Modifiers
        private readonly ElementModifier _elementModifier;
        private readonly ElementCopier _elementCopier;
        private readonly WallProfileModifier _wallProfileModifier;

        // Deleters
        private readonly ElementDeleter _elementDeleter;
        private readonly OpeningDeleter _openingDeleter;

        // View managers
        private readonly ViewVisibilityManager _viewVisibilityManager;

        public CommandFacade(UIDocument uidoc, IElementCache cache)
        {
            _uidoc = uidoc ?? throw new ArgumentNullException(nameof(uidoc));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
            _doc = uidoc.Document;

            // Initialize creators
            _wallCreator = new WallCreator(_doc, _cache);
            _openingCreator = new OpeningCreator(_doc, _cache);
            _floorCeilingCreator = new FloorCeilingCreator(_doc, _cache);
            _structuralCreator = new StructuralCreator(_doc, _cache);
            _gridLevelCreator = new GridLevelCreator(_doc, _cache);
            _roomCreator = new RoomCreator(_doc, _cache);
            _sheetCreator = new SheetCreator(_doc);

            // Initialize modifiers
            _elementModifier = new ElementModifier(_doc);
            _elementCopier = new ElementCopier(_doc, _cache);
            _wallProfileModifier = new WallProfileModifier(_doc);

            // Initialize deleters
            _elementDeleter = new ElementDeleter(_doc, _cache);
            _openingDeleter = new OpeningDeleter(_doc);

            // Initialize view managers
            _viewVisibilityManager = new ViewVisibilityManager(_uidoc, _cache);
        }

        /// <summary>
        /// Invalidate cache - call after creating new grids/levels/types
        /// </summary>
        public void InvalidateCache()
        {
            _cache.Invalidate();
        }

        #region Creation Methods

        public string CreateWall(string gridStart, string gridEnd, string levelName, double? height,
                                  string baseLevelName, string topLevelName, string wallType = null,
                                  string startPoint = null, string endPoint = null)
            => _wallCreator.CreateWall(gridStart, gridEnd, levelName, height, baseLevelName, topLevelName, wallType, startPoint, endPoint);

        public string CreateDoor(string wallId, double positionAlongWall, string levelName, string doorType = null)
            => _openingCreator.CreateDoor(wallId, positionAlongWall, levelName, doorType);

        public string CreateWindow(string wallId, double positionAlongWall, double sillHeight, string levelName, string windowType = null)
            => _openingCreator.CreateWindow(wallId, positionAlongWall, sillHeight, levelName, windowType);

        public string CreateFloor(string levelName, string boundaryPoints, string floorType = null)
            => _floorCeilingCreator.CreateFloor(levelName, boundaryPoints, floorType);

        public string CreateCeiling(string levelName, string boundaryPoints, string ceilingType = null, double heightOffset = 2700)
            => _floorCeilingCreator.CreateCeiling(levelName, boundaryPoints, ceilingType, heightOffset);

        public string CreateColumn(string gridX, string gridY, string baseLevelName, string topLevelName, string columnType = null)
            => _structuralCreator.CreateColumn(gridX, gridY, baseLevelName, topLevelName, columnType);

        public string CreateBeam(string startGridX, string startGridY, string endGridX, string endGridY, string levelName, string beamType = null)
            => _structuralCreator.CreateBeam(startGridX, startGridY, endGridX, endGridY, levelName, beamType);

        public string CreateGrid(string gridName, double startX, double startY, double endX, double endY)
            => _gridLevelCreator.CreateGrid(gridName, startX, startY, endX, endY);

        public string CreateLevel(string levelName, double elevation)
            => _gridLevelCreator.CreateLevel(levelName, elevation);

        public string CreateRoom(string levelName, double x, double y, string roomName = null, string roomNumber = null)
            => _roomCreator.CreateRoom(levelName, x, y, roomName, roomNumber);

        public string CreateSheet(string sheetNumber, string sheetName, string titleBlockName = null)
            => _sheetCreator.CreateSheet(sheetNumber, sheetName, titleBlockName);

        #endregion

        #region Modification Methods

        public string ModifyElementParameter(string elementIdStr, string parameterName, string newValue)
            => _elementModifier.ModifyElementParameter(elementIdStr, parameterName, newValue);

        public string MoveElement(string elementIdStr, double deltaX, double deltaY, double deltaZ)
            => _elementModifier.MoveElement(elementIdStr, deltaX, deltaY, deltaZ);

        public string RotateElement(string elementIdStr, double angle)
            => _elementModifier.RotateElement(elementIdStr, angle);

        public string CopyElement(string elementIdStr, double deltaX, double deltaY, double deltaZ)
            => _elementCopier.CopyElement(elementIdStr, deltaX, deltaY, deltaZ);

        public string CopyElementToLevel(string elementIdStr, string targetLevelName)
            => _elementCopier.CopyElementToLevel(elementIdStr, targetLevelName);

        public string ResetWallProfile(string wallId)
            => _wallProfileModifier.ResetWallProfile(wallId);

        #endregion

        #region Deletion Methods

        public string DeleteElement(string elementIdStr)
            => _elementDeleter.DeleteElement(elementIdStr);

        public string DeleteElementsByFilter(string categoryName, string levelName = null, string wallFunction = null, bool dryRun = true)
            => _elementDeleter.DeleteElementsByFilter(categoryName, levelName, wallFunction, dryRun);

        public string DeleteElementsBetweenGrids(string gridName1, string gridName2, string categoryName, string levelName = null, bool dryRun = true)
            => _elementDeleter.DeleteElementsBetweenGrids(gridName1, gridName2, categoryName, levelName, dryRun);

        public string DeleteWallOpenings(string wallId, string[] openingIds = null)
            => _openingDeleter.DeleteWallOpenings(wallId, openingIds);

        #endregion

        #region View Visibility Methods

        public string HideCategories(string[] categoryNames, string levelName = null)
            => _viewVisibilityManager.HideCategories(categoryNames, levelName);

        public string ShowCategories(string[] categoryNames, string levelName = null)
            => _viewVisibilityManager.ShowCategories(categoryNames, levelName);

        public string IsolateCategories(string[] categoryNames, string levelName = null)
            => _viewVisibilityManager.IsolateCategories(categoryNames, levelName);

        public string ResetView()
            => _viewVisibilityManager.ResetView();

        // Element-level visibility methods (by specific element IDs)
        public string IsolateElements(string[] elementIds)
            => _viewVisibilityManager.IsolateElements(elementIds);

        public string HideElementsByIds(string[] elementIds)
            => _viewVisibilityManager.HideElementsByIds(elementIds);

        public string ShowElementsByIds(string[] elementIds)
            => _viewVisibilityManager.ShowElementsByIds(elementIds);

        public string SelectElements(string[] elementIds, bool clearExisting = true)
            => _viewVisibilityManager.SelectElements(elementIds, clearExisting);

        #endregion
    }
}
