# Revit Plugin Modular Architecture Refactoring Plan

## Problem Statement
The codebase has scalability issues with 3 massive files:
- **RevitContextProvider.cs** - 4,727 lines (50%+ of C# code)
- **CommandExecutor.cs** - 1,799 lines
- **ChatWindow.xaml.cs** - 1,014 lines

Current architecture: Only 4 folders, no interfaces, tightly coupled.

## Goals
1. No file exceeds 500 lines
2. Clear separation of concerns
3. Proper interfaces for testability
4. Scalable folder structure
5. Practical for a plugin (not over-engineered)

## Key Decisions
- **Facade Pattern**: Use `QueryFacade` and `CommandFacade` to aggregate modules (simpler DI, backward compatible)
- **Namespaces**: Hierarchical (`RevitGeminiChat.Queries.Walls`, `RevitGeminiChat.Commands.Creation`, etc.)
- **Python**: Include in refactoring scope
- **Execution**: Phased approach - complete one phase, test, then proceed

---

## Proposed Folder Structure

```
src/
├── Core/
│   ├── Abstractions/                    # Interfaces
│   │   ├── IRevitContext.cs
│   │   ├── IElementCache.cs
│   │   └── ICommandExecutor.cs
│   ├── Cache/
│   │   ├── ElementCache.cs
│   │   └── CacheLookupHelpers.cs
│   ├── Helpers/
│   │   ├── UnitConversions.cs
│   │   ├── GridHelpers.cs
│   │   ├── GeometryHelpers.cs
│   │   └── CategoryMapper.cs
│   └── Command.cs                       # Entry point (existing)
│
├── Queries/                             # From RevitContextProvider
│   ├── Context/
│   │   ├── ProjectContextProvider.cs
│   │   └── ProjectStatisticsProvider.cs
│   ├── Elements/
│   │   ├── ElementFinder.cs
│   │   ├── ElementDetailsProvider.cs
│   │   └── ElementDimensionsProvider.cs
│   ├── Listing/
│   │   ├── GridLister.cs
│   │   ├── LevelLister.cs
│   │   └── TypeLister.cs
│   ├── Walls/
│   │   ├── WallAnalyzer.cs
│   │   └── WallOpeningsAnalyzer.cs
│   ├── Floors/
│   │   ├── FloorAnalyzer.cs
│   │   └── FloorConnectionAnalyzer.cs
│   ├── Spatial/
│   │   ├── VolumeCalculator.cs
│   │   ├── DistanceCalculator.cs
│   │   ├── OverlapDetector.cs
│   │   └── DisconnectionDetector.cs
│   └── QueryFacade.cs                   # Aggregates all providers
│
├── Commands/                            # From CommandExecutor
│   ├── Creation/
│   │   ├── WallCreator.cs
│   │   ├── OpeningCreator.cs
│   │   ├── FloorCeilingCreator.cs
│   │   ├── StructuralCreator.cs
│   │   ├── GridLevelCreator.cs
│   │   └── RoomCreator.cs
│   ├── Modification/
│   │   ├── ElementModifier.cs
│   │   └── ElementCopier.cs
│   ├── Deletion/
│   │   └── ElementDeleter.cs
│   ├── CommandFacade.cs                 # Aggregates all commands
│   └── RevitCommandHandler.cs           # Existing (Idling handler)
│
├── Services/
│   ├── Communication/
│   │   ├── WebSocketClient.cs           # Existing
│   │   └── MessageProtocol.cs
│   └── FunctionRouting/
│       ├── FunctionRouter.cs
│       └── FunctionRegistry.cs
│
├── UI/
│   ├── ChatWindow.xaml                  # Existing
│   ├── ChatWindow.xaml.cs               # Simplified
│   └── Components/
│       ├── MessageDisplay.cs
│       ├── MessageParser.cs
│       ├── ImageHandler.cs
│       └── TextDirectionHelper.cs
│
└── Extensions/
    └── RevitExtensions.cs
```

---

## Split Strategy

### RevitContextProvider.cs (4,727 lines -> 17 files)

| New File | Methods | Est. Lines |
|----------|---------|------------|
| `Queries/Context/ProjectContextProvider.cs` | GetProjectContext, GetSelectedElementsContext | ~200 |
| `Queries/Context/ProjectStatisticsProvider.cs` | GetProjectStatistics, GetElementCounts | ~150 |
| `Queries/Elements/ElementFinder.cs` | FindElementsBetweenGrids, FindElementsByCategory, FindElementsByLevel | ~250 |
| `Queries/Elements/ElementDetailsProvider.cs` | GetElementDetails, FormatSingleElementDetails | ~200 |
| `Queries/Elements/ElementDimensionsProvider.cs` | FindElementsByDimensions, GetElementDimensions | ~400 |
| `Queries/Listing/GridLister.cs` | ListAllGrids, FindGridByName | ~100 |
| `Queries/Listing/LevelLister.cs` | ListAllLevels, FindLevelByName | ~100 |
| `Queries/Listing/TypeLister.cs` | ListAllWallTypes, ListAllDoorTypes, ListAllWindowTypes | ~250 |
| `Queries/Walls/WallAnalyzer.cs` | GetWallsByType, IsStructuralWall | ~250 |
| `Queries/Walls/WallOpeningsAnalyzer.cs` | GetWallOpenings, AnalyzeWallOpenings, GetOpeningsByType | ~500 |
| `Queries/Floors/FloorAnalyzer.cs` | GetFloorsByLevel, GetFloorArea | ~250 |
| `Queries/Floors/FloorConnectionAnalyzer.cs` | AnalyzeFloorConnections | ~400 |
| `Queries/Spatial/VolumeCalculator.cs` | CalculateElementVolume, GetElementVolume | ~300 |
| `Queries/Spatial/DistanceCalculator.cs` | MeasureDistanceBetweenElements | ~350 |
| `Queries/Spatial/OverlapDetector.cs` | FindOverlappingElements, CheckElementOverlap | ~300 |
| `Queries/Spatial/DisconnectionDetector.cs` | FindDisconnectedElements, FindMultiLevelElements | ~400 |
| `Queries/QueryFacade.cs` | Aggregates all providers | ~150 |

### CommandExecutor.cs (1,799 lines -> 12 files)

| New File | Methods | Est. Lines |
|----------|---------|------------|
| `Core/Cache/ElementCache.cs` | InitializeCache, InvalidateCache | ~150 |
| `Core/Cache/CacheLookupHelpers.cs` | FindGrid, FindLevel, FindWallType, etc. | ~150 |
| `Commands/Creation/WallCreator.cs` | CreateWall | ~200 |
| `Commands/Creation/OpeningCreator.cs` | CreateDoor, CreateWindow | ~200 |
| `Commands/Creation/FloorCeilingCreator.cs` | CreateFloor, CreateCeiling | ~200 |
| `Commands/Creation/StructuralCreator.cs` | CreateColumn, CreateBeam | ~200 |
| `Commands/Creation/GridLevelCreator.cs` | CreateGrid, CreateLevel | ~100 |
| `Commands/Creation/RoomCreator.cs` | CreateRoom | ~70 |
| `Commands/Modification/ElementModifier.cs` | ModifyElementParameter, MoveElement, RotateElement | ~200 |
| `Commands/Modification/ElementCopier.cs` | CopyElement, CopyElementToLevel | ~150 |
| `Commands/Deletion/ElementDeleter.cs` | DeleteElement, DeleteElementsByFilter | ~250 |
| `Commands/CommandFacade.cs` | Aggregates all commands | ~150 |

### ChatWindow.xaml.cs (1,014 lines -> 6 files)

| New File | Methods | Est. Lines |
|----------|---------|------------|
| `Services/FunctionRouting/FunctionRouter.cs` | ExecuteFunctionAsync (30+ cases) | ~250 |
| `Services/FunctionRouting/FunctionRegistry.cs` | Function name mapping | ~100 |
| `UI/Components/MessageDisplay.cs` | AddUserMessage, AddAIMessage, AddSystemMessage | ~200 |
| `UI/Components/MessageParser.cs` | ParseMessageParagraph, ParseFormattedLine | ~100 |
| `UI/Components/ImageHandler.cs` | Image attachment logic | ~100 |
| `UI/Components/TextDirectionHelper.cs` | RTL/LTR detection | ~50 |
| `UI/ChatWindow.xaml.cs` (simplified) | Event handlers, lifecycle | ~250 |

---

## Interfaces to Introduce

```csharp
// IRevitContext - All query operations
public interface IRevitContext
{
    string GetProjectContext();
    string GetSelectedElementsContext();
    string FindElementsByCategory(string categoryName, string levelName = null, int limit = 50);
    // ... all 25 query methods
}

// IElementCache - Caching system
public interface IElementCache
{
    void Initialize();
    void Invalidate();
    Grid FindGrid(string name);
    Level FindLevel(string name);
    WallType FindWallType(string name);
    // ... type finders
}

// ICommandExecutor - All write operations
public interface ICommandExecutor
{
    void InvalidateCache();
    string CreateWall(...);
    string CreateDoor(...);
    // ... all command methods
}

// IFunctionRouter - Function call routing
public interface IFunctionRouter
{
    Task<string> ExecuteAsync(string functionName, JObject args);
    bool IsQueryFunction(string functionName);
    bool IsCommandFunction(string functionName);
}
```

---

## Migration Strategy (7 Phases)

**Approach**: Complete each phase fully, test/build, then proceed to next phase.

### Phase 1: Extract Helpers (Low Risk) - C#
1. Create `Core/Helpers/UnitConversions.cs` - Extract `* 304.8` conversions
2. Create `Core/Helpers/CategoryMapper.cs` - Extract `GetBuiltInCategory`
3. Create `Core/Helpers/GridHelpers.cs` - Extract grid intersection logic
4. Create `Core/Helpers/GeometryHelpers.cs` - Extract bounding box helpers
**Test**: Build solution, verify no regressions

### Phase 2: Extract Cache System (Medium Risk) - C#
5. Create `Core/Abstractions/IElementCache.cs`
6. Create `Core/Cache/ElementCache.cs`
7. Create `Core/Cache/CacheLookupHelpers.cs`
8. Update CommandExecutor to use new cache
**Test**: Build, test cache initialization and invalidation

### Phase 3: Split CommandExecutor (Medium Risk) - C#
9. Create all `Commands/Creation/*.cs` files (6 files)
10. Create all `Commands/Modification/*.cs` files (2 files)
11. Create `Commands/Deletion/ElementDeleter.cs`
12. Create `Commands/CommandFacade.cs`
13. Update RevitCommandHandler to use CommandFacade
**Test**: Build, test element creation/modification in Revit

### Phase 4: Split RevitContextProvider (Medium Risk) - C#
14. Create `Core/Abstractions/IRevitContext.cs`
15. Create all `Queries/**/*.cs` files (16 files)
16. Create `Queries/QueryFacade.cs`
**Test**: Build, test all query functions via chat

### Phase 5: Split ChatWindow (Lower Risk) - C#
17. Create `Services/FunctionRouting/*.cs` files (2 files)
18. Create all `UI/Components/*.cs` files (4 files)
19. Simplify ChatWindow.xaml.cs
**Test**: Build, test full chat interaction workflow

### Phase 6: Python Refactoring
20. Create new folder structure under `mcp-server/`
21. Split `query_tools.py` into 3 modules
22. Split `command_tools.py` into 3 modules
23. Move services to `services/` folder
24. Create `main.py` entry point
25. Update all imports
**Test**: Run Python server, verify WebSocket communication

### Phase 7: Cleanup
26. Create `Extensions/RevitExtensions.cs`
27. Update all namespaces to hierarchical structure
28. Remove original large files (now empty)
29. Update `.csproj` with new file references
**Test**: Full end-to-end test of all functionality

---

## File Count Summary

| Area | Before | After |
|------|--------|-------|
| Core | 1 file | 8 files |
| Queries | 1 file | 17 files |
| Commands | 2 files | 12 files |
| Services | 1 file | 4 files |
| UI | 2 files | 6 files |
| **Total** | **7 files** | **47 files** |

All files target 100-400 lines (under 500-line limit).

---

## Critical Files to Modify

1. `src/Core/RevitContextProvider.cs` - Decompose into 17 query files
2. `src/Commands/CommandExecutor.cs` - Decompose into 12 command files
3. `src/UI/ChatWindow.xaml.cs` - Simplify, extract 6 component files
4. `src/Commands/RevitCommandHandler.cs` - Update to use CommandFacade
5. `src/Core/Command.cs` - Update as composition root

---

## Dependency Injection Approach

Simple constructor injection (no DI container needed for a plugin):

```csharp
// In Command.cs (entry point)
public Result Execute(...)
{
    IElementCache cache = new ElementCache(doc);
    ICommandExecutor commandExecutor = new CommandFacade(uidoc, cache);
    IRevitContext queryFacade = new QueryFacade(doc, uidoc);

    RevitCommandHandler commandHandler = new RevitCommandHandler(uidoc, commandExecutor);
    ChatWindow window = new ChatWindow(queryFacade, commandHandler);
    window.Show();

    return Result.Succeeded;
}
```

---

## Python MCP Server Refactoring

### Current State (mcp-server/ - 1,538 lines, 6 files)
- `tools/query_tools.py` - 498 lines
- `tools/command_tools.py` - 487 lines
- `gemini_client.py` - 274 lines
- `websocket_server.py` - 248 lines
- `config.py` - 30 lines

### Proposed Structure

```
mcp-server/
├── core/
│   ├── __init__.py
│   ├── config.py                    # Existing (move here)
│   └── protocols.py                 # Message types, dataclasses
│
├── tools/
│   ├── __init__.py
│   ├── queries/                     # Split query_tools.py
│   │   ├── __init__.py
│   │   ├── element_queries.py       # Element search functions
│   │   ├── listing_queries.py       # List grids/levels/types
│   │   └── analysis_queries.py      # Analysis functions
│   └── commands/                    # Split command_tools.py
│       ├── __init__.py
│       ├── creation_commands.py     # Create element functions
│       ├── modification_commands.py # Modify/move/copy functions
│       └── deletion_commands.py     # Delete functions
│
├── services/
│   ├── __init__.py
│   ├── gemini_client.py             # Existing (move here)
│   └── websocket_server.py          # Existing (move here)
│
└── main.py                          # Entry point
```

### Python Split Strategy

| Original File | New Files | Est. Lines Each |
|--------------|-----------|-----------------|
| `tools/query_tools.py` (498) | `tools/queries/element_queries.py`, `listing_queries.py`, `analysis_queries.py` | ~150-180 |
| `tools/command_tools.py` (487) | `tools/commands/creation_commands.py`, `modification_commands.py`, `deletion_commands.py` | ~150-180 |
| `gemini_client.py` (274) | `services/gemini_client.py` | ~274 (OK as-is) |
| `websocket_server.py` (248) | `services/websocket_server.py` | ~248 (OK as-is) |

### Python Phase (Add to Phase 6)
1. Create new folder structure under `mcp-server/`
2. Split `query_tools.py` into 3 query modules
3. Split `command_tools.py` into 3 command modules
4. Move `gemini_client.py` and `websocket_server.py` to `services/`
5. Create `main.py` entry point
6. Update imports throughout

---

## Final File Count Summary

| Area | Before | After |
|------|--------|-------|
| C# Core | 1 file | 8 files |
| C# Queries | 1 file | 17 files |
| C# Commands | 2 files | 12 files |
| C# Services | 1 file | 4 files |
| C# UI | 2 files | 6 files |
| **C# Total** | **7 files** | **47 files** |
| Python tools | 2 files | 6 files |
| Python services | 2 files | 2 files |
| Python core | 1 file | 2 files |
| **Python Total** | **5 files** | **10 files** |
| **Grand Total** | **12 files** | **57 files** |

All files target 100-400 lines (under 500-line limit).
