# Structor Client Documentation

## Overview

Structor is a WPF-based AI assistant plugin for Autodesk Revit 2026 that communicates with a FastAPI backend powered by Google Gemini. The plugin enables architects and engineers to interact with Revit using natural language.

**Key Capabilities:**
- Chat-based AI interaction with Revit projects
- Real-time tool execution via Revit Idling event
- Firebase authentication with secure token management
- Dual API support: Legacy Chat API and ADK Task API
- Feedback system for model improvement
- Chat history and conversation resumption
- Image attachment support for visual queries

---

## Project Structure

```
client/
├── Structor.csproj              # .NET 8 project file (WPF)
├── Properties/
│   └── AssemblyInfo.cs          # Assembly metadata
├── Resources/
│   ├── chat_icon_16.png         # Ribbon button icon (small)
│   └── chat_icon_32.png         # Ribbon button icon (large)
└── src/
    ├── Core/
    │   ├── Application.cs       # IExternalApplication entry point
    │   ├── Command.cs           # IExternalCommand for OpenChatCommand
    │   ├── Abstractions/
    │   │   └── IElementCache.cs # Cache interface
    │   ├── Cache/
    │   │   ├── ElementCache.cs  # Dictionary-based caching
    │   │   └── CacheLookupHelpers.cs # Fuzzy matching
    │   ├── Configuration/
    │   │   └── AppSettings.cs   # Cloud API URL, Firebase config
    │   └── Security/
    │       └── TokenProtector.cs # DPAPI encryption/decryption
    │
    ├── Commands/                # Write operations
    │   ├── CommandFacade.cs     # Aggregates all commands
    │   ├── RevitCommandHandler.cs # Idling event queue
    │   ├── Creation/
    │   │   ├── WallCreator.cs
    │   │   ├── OpeningCreator.cs
    │   │   ├── FloorCeilingCreator.cs
    │   │   ├── StructuralCreator.cs
    │   │   ├── GridLevelCreator.cs
    │   │   ├── RoomCreator.cs
    │   │   └── SheetCreator.cs
    │   ├── Modification/
    │   │   ├── ElementModifier.cs
    │   │   ├── ElementCopier.cs
    │   │   └── WallProfileModifier.cs
    │   ├── Deletion/
    │   │   ├── ElementDeleter.cs
    │   │   └── OpeningDeleter.cs
    │   └── View/
    │       └── ViewVisibilityManager.cs
    │
    ├── Queries/                 # Read-only operations
    │   ├── QueryFacade.cs       # Aggregates all queries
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
    │   │   ├── WallOpeningsAnalyzer.cs
    │   │   └── WallGeometryProvider.cs
    │   ├── Floors/
    │   │   ├── FloorAnalyzer.cs
    │   │   ├── FloorConnectionAnalyzer.cs
    │   │   ├── SlopedFloorAnalyzer.cs
    │   │   └── FloorOpeningsAnalyzer.cs
    │   ├── Beams/
    │   │   └── SlopedBeamAnalyzer.cs
    │   └── Spatial/
    │       ├── VolumeCalculator.cs
    │       ├── DistanceCalculator.cs
    │       ├── OverlapDetector.cs
    │       └── DisconnectionDetector.cs
    │
    ├── Services/
    │   ├── CloudApiClient.cs         # Legacy Chat API
    │   ├── TaskApiClient.cs          # ADK Task API
    │   ├── FirebaseAuthService.cs    # Firebase Authentication
    │   ├── FirebaseTokenStore.cs     # Secure token storage
    │   └── FunctionRouting/
    │       ├── FunctionRouter.cs     # Routes server calls
    │       └── FunctionRegistry.cs   # Registry of functions
    │
    └── UI/
        ├── ChatWindow.xaml.cs        # Modeless chat window
        ├── ChatWindow.xaml
        ├── ChatPage.xaml.cs          # Dockable pane
        ├── ChatPage.xaml
        ├── FirebaseLoginDialog.xaml.cs
        ├── FirebaseLoginDialog.xaml
        └── Components/
            ├── MessageDisplay.cs
            ├── MessageParser.cs
            ├── ImageHandler.cs
            ├── TextDirectionHelper.cs
            └── TimelinePanel.cs
```

---

## Architecture

### High-Level Flow

```
User Types Message in Revit
        ↓
ChatWindow/ChatPage (WPF UI)
        ↓
FirebaseAuthService (Login if needed)
        ↓
CloudApiClient or TaskApiClient
        ↓
FastAPI Server (Cloud Run)
        ↓
Server V3 Pipeline: Pinecone → Gemini → Tools
        ↓
Tool Execution:
  ├─ Query functions → Execute via QueryFacade (sync)
  └─ Command functions → Queue via RevitCommandHandler (Idling)
        ↓
Results sent back to server
        ↓
AI generates response
        ↓
MessageDisplay renders response
```

### Key Architectural Patterns

1. **Facade Pattern**
   - `QueryFacade`: 35+ lazy-initialized query providers
   - `CommandFacade`: 26+ command implementations

2. **Idling Event Pattern** (Critical for Revit)
   - `RevitCommandHandler` processes commands via Idling event
   - Faster than ExternalEvent
   - ConcurrentQueue for thread-safe queuing

3. **Function Routing Pattern**
   - `FunctionRegistry`: Declares all 80+ functions
   - `FunctionRouter`: Routes server calls to correct handler
   - Query functions execute directly
   - Command functions queue for Idling event

4. **Cache-First Design**
   - `ElementCache`: Caches grids, levels, types
   - `CacheLookupHelpers`: Fuzzy matching for names
   - Invalidated after creation operations

5. **Lazy Initialization**
   - Providers only initialized when first accessed

6. **Dual API Support**
   - `CloudApiClient`: Legacy Chat API
   - `TaskApiClient`: ADK Task API (polling-based)
   - Feature flag: `UseAgenticMode`

---

## Revit Integration

### IExternalApplication (Startup)

**File:** `src/Core/Application.cs`

```
StructorApplication : IExternalApplication
├── OnStartup():
│   ├── CreateRibbonUI()          # Ribbon tab + Chat Panel button
│   ├── RegisterDockablePane()    # Chat as side panel
│   └── Subscribe to ViewActivated
│
└── OnShutdown():
    ├── UnregisterIdlingHandler()
    └── Cleanup()
```

**Flow:**
1. Revit loads plugin at startup
2. Creates "Structor" ribbon tab with "Chat Panel" button
3. Registers dockable pane (550x750 pixels)
4. Subscribes to ViewActivated for context updates

### Idling Event for Async Commands

**File:** `src/Commands/RevitCommandHandler.cs`

```
RevitCommandHandler
├── RegisterIdlingHandler(UIApplication)
├── ExecuteCommandAsync(functionName, args) → Task<string>
├── OnIdling() → Processes one request per idle cycle
└── UnregisterIdlingHandler()
```

**Why Idling?**
- Faster than ExternalEvent (no scheduling delay)
- Avoids UI blocking
- ConcurrentQueue ensures thread-safety

### Transaction Management

All write operations use Revit transactions:

```csharp
using (Transaction txn = new Transaction(_doc))
{
    txn.Start("Create Wall");
    // Revit API calls
    txn.Commit();
}
```

---

## Commands (Write Operations)

### Categories

| Category | Classes | Operations |
|----------|---------|------------|
| **Creation** | 8 | CreateWall, CreateDoor, CreateFloor, CreateColumn, CreateBeam, CreateGrid, CreateLevel, CreateRoom, CreateSheet |
| **Modification** | 3 | ModifyElementParameter, MoveElement, RotateElement, CopyElement, ResetWallProfile |
| **Deletion** | 2 | DeleteElement, DeleteElementsByFilter, DeleteWallOpenings |
| **View** | 1 | HideCategories, ShowCategories, IsolateCategories, ResetView, SelectElements |

### Example: CreateWall

```csharp
CommandFacade.CreateWall(gridStart, gridEnd, levelName, height, ...)
  └─ WallCreator.CreateWall()
     ├─ Resolve grids/levels via cache
     ├─ Get wall type from cache
     ├─ Create wall between points
     └─ Return JSON: { "id": "12345", "name": "Wall A-1" }
```

### Key Features

1. **Dry Run Mode** - Deletion commands support `dryRun=true`
2. **Parameter Modification** - Handles built-in and custom parameters
3. **Copy with Context** - By offset or to level

---

## Queries (Read-Only Operations)

### Query Providers (40+ queries)

#### Context
- `GetProjectContext()`: Project name, path, location
- `GetProjectStatistics()`: Element counts by category/level

#### Elements
- `FindElementsBetweenGrids(grid1, grid2)`
- `FindElementsByCategory(category, level)`
- `GetElementDetails(elementId)`
- `FindElementsByDimensions(height, width)`

#### Listing
- `ListAllGrids()`, `ListAllLevels()`
- `ListAllWallTypes()`, `ListAllDoorTypes()`, `ListAllWindowTypes()`

#### Wall Analysis
- `GetWallsByType(structural/architectural)`
- `GetWallOpenings(wallId)`
- `AnalyzeWallOpenings()`
- `GetWallsWithGeometry()`

#### Floor Analysis
- `GetFloorsByLevel()`
- `AnalyzeFloorConnections()`
- `AnalyzeSlopedFloors()`
- `AnalyzeFloorOpenings()`
- `FindFloorElevationChanges()`

#### Spatial Analysis
- `CalculateElementVolume()`
- `MeasureDistanceBetweenElements()`
- `FindOverlappingElements()`
- `FindHangingColumns()`

---

## Facades

### QueryFacade

Single entry point for all read-only operations:

```csharp
public class QueryFacade
{
    // Lazy-initialized providers
    private ProjectContextProvider _projectContext;
    private ElementFinder _elementFinder;
    // ... 20+ more

    // Properties initialize on first access
    public ProjectContextProvider ProjectContext =>
        _projectContext ??= new ProjectContextProvider(_doc, _uidoc);

    // Convenience methods delegate to providers
    public string GetProjectContext() => ProjectContext.GetProjectContext();
    public string ListAllGrids() => GridLister.ListAllGrids();
    // ... 35+ more
}
```

### CommandFacade

Single entry point for all write operations:

```csharp
public class CommandFacade
{
    private WallCreator _wallCreator;
    private FloorCeilingCreator _floorCeilingCreator;
    private ElementDeleter _elementDeleter;
    // ... others

    public string CreateWall(gridStart, gridEnd, ...) =>
        _wallCreator.CreateWall(gridStart, gridEnd, ...);

    public string DeleteElement(elementId) =>
        _elementDeleter.DeleteElement(elementId);

    public string InvalidateCache() { _cache.Invalidate(); }
}
```

---

## Function Routing

### FunctionRegistry

Declares all available functions:

```csharp
public static class FunctionRegistry
{
    private static readonly HashSet<string> QueryFunctions = new()
    {
        "findElementsBetweenGrids", "findElementsByCategory", "getProjectStatistics",
        "getWallsByType", "getFloorsByLevel", ...
    };

    private static readonly HashSet<string> CommandFunctions = new()
    {
        "createWall", "createDoor", "deleteElement", "modifyElementParameter", ...
    };

    public static bool IsQueryFunction(string name) => QueryFunctions.Contains(name);
    public static bool IsCommandFunction(string name) => CommandFunctions.Contains(name);
}
```

### FunctionRouter

Routes function calls to correct handler:

```csharp
public class FunctionRouter
{
    public async Task<string> ExecuteAsync(string functionName, JObject args)
    {
        if (IsQueryFunction(functionName))
            return ExecuteQueryFunction(functionName, args); // Sync

        if (IsCommandFunction(functionName))
            return await _commandHandler.ExecuteCommandAsync(functionName, args); // Async

        return $"Error: Unknown function '{functionName}'";
    }
}
```

---

## Services

### CloudApiClient (Legacy)

HTTP client for Chat API:

```csharp
public class CloudApiClient
{
    public async Task<bool> CreateSessionAsync(string projectContext, string language);
    public async Task<ChatResponse> SendMessageAsync(string message, string imageBase64);
    public async Task<ChatResponse> SendFunctionResponseAsync(string funcName, string result);
    public async Task<List<ConversationSummary>> GetConversationsAsync(int limit);
    public async Task<FeedbackResponse> SubmitFeedbackAsync(...);
}
```

### TaskApiClient (ADK)

HTTP client for Task API:

```csharp
public class TaskApiClient
{
    public async Task<TaskInfo> CreateTaskAsync(string sessionId, string message, string projectContext);
    public async Task<TaskStatusInfo> GetTaskStatusAsync(string taskId);
    public async Task<List<PendingToolCall>> GetPendingCallsAsync(string taskId);
    public async Task SubmitToolResultAsync(string taskId, string callId, string result, bool success);
    public async Task<TaskResult> ProcessTaskAsync(taskId, toolExecutor, confirmationHandler, ...);
}
```

### FirebaseAuthService

Firebase Authentication REST API:

```csharp
public class FirebaseAuthService
{
    public async Task<FirebaseAuthSession> SignInWithEmailPasswordAsync(string email, string password);
    public async Task<FirebaseAuthSession> SignUpAsync(string email, string password);
    public async Task<FirebaseAuthSession> RefreshTokenAsync(string refreshToken);
    public static bool IsTokenExpiring(string idToken, TimeSpan skew);
}
```

### FirebaseTokenStore

Secure DPAPI encryption/decryption:

```csharp
public class FirebaseTokenStore
{
    public string GetIdToken() => TokenProtector.Unprotect(_settings.FirebaseIdToken);
    public string GetRefreshToken() => TokenProtector.Unprotect(_settings.FirebaseRefreshToken);
    public void Save(FirebaseAuthSession session);
    public void Clear();
}
```

---

## UI Components

### ChatWindow / ChatPage

Main chat interface (~1,700 lines each):

```
ChatWindow
├── Constructor() → Create API clients, auth, routing
├── OnWindowLoaded() → InitializeConnectionAsync()
├── SendMessage() → Route to Task API or Legacy API
├── SendMessageViaTaskApiAsync() → Process with tool executor
├── SendMessageViaLegacyApiAsync() → Function call loop
├── Timeline Panel → Shows task execution steps
├── Confirmation Dialog → For destructive actions
└── Sidebar → Chat history
```

### FirebaseLoginDialog

Modal dialog for authentication:
- Email/password fields
- Sign In/Sign Up buttons
- Error message display

### MessageDisplay

Renders AI/user/system messages:
- Markdown parsing (headers, code blocks, lists)
- Feedback buttons (thumbs up/down)
- RTL/LTR text support

---

## Configuration

### AppSettings

**Location:** `%AppData%\Structor\settings.json`

```json
{
  "CloudApiUrl": "https://structor-server-xxx.run.app",
  "FirebaseApiKey": "AIzaSy...",
  "FirebaseProjectId": "structor-10d26",
  "FirebaseIdToken": "[DPAPI-ENCRYPTED]",
  "FirebaseRefreshToken": "[DPAPI-ENCRYPTED]",
  "FirebaseUserId": "user123",
  "FirebaseEmail": "user@example.com",
  "PreferredLanguage": "he",
  "RequestTimeoutSeconds": 300,
  "UseAgenticMode": true
}
```

---

## Cache Strategy

### ElementCache

Caches grids, levels, types for O(1) lookup:

```csharp
public class ElementCache : IElementCache
{
    public IReadOnlyList<Grid> Grids =>
        _gridsCache ??= new FilteredElementCollector(_doc)
            .OfCategory(BuiltInCategory.OST_Grids)
            .Cast<Grid>().ToList();

    public IReadOnlyDictionary<string, WallType> WallTypes =>
        _wallTypesCache ??= ...;

    public void Invalidate() { /* Clear all */ }
    public Grid FindGrid(string name) { /* Lookup + fuzzy */ }
}
```

### CacheLookupHelpers

Fuzzy matching for element names:
1. Exact match (case-insensitive)
2. Prefix match ("A" matches "A1")
3. Contains match ("1" matches "A-1")

---

## Authentication Flow

```
First Time User:
1. Open ChatWindow
2. Check for stored tokens → None
3. Show FirebaseLoginDialog
4. User enters email/password
5. SignInWithEmailPasswordAsync()
6. Save encrypted tokens
7. Create API session
8. Display welcome

Returning User:
1. Find stored tokens
2. Check expiry → Refresh if needed
3. Create API session
4. Load chat history

Token Expiry:
1. API returns 401
2. Clear cache
3. Prompt for re-login
4. Reconnect
```

---

## Message Flow: Task API

```
1. User types message → SendMessageViaTaskApiAsync()

2. POST /api/v1/tasks
   { "session_id": "...", "message": "Create a wall" }

3. ProcessTaskAsync() loop:
   while (!completed) {
       GET /tasks/{id} → Check status
       GET /tasks/{id}/pending-calls → Get tool calls
       Execute tools via FunctionRouter
       POST /tasks/{id}/tool-result → Submit results
   }

4. Display AI response
```

---

## Dependencies

| Package | Version | Purpose |
|---------|---------|---------|
| **Newtonsoft.Json** | 13.0.3 | JSON serialization |
| **System.Management** | 8.0.0 | Windows system info |
| **RevitAPI.dll** | 2026 | Revit SDK |
| **RevitAPIUI.dll** | 2026 | Revit UI SDK |

---

## Build & Deployment

### 1. Build Pipeline (`Build-Package.ps1`)

We use a PowerShell script to automate the production build and packaging.

```powershell
.\Build-Package.ps1
```

**What it does:**
1.  Cleans previous builds.
2.  Builds `Structor.csproj` in **Release** mode.
3.  Copies the following to a `dist/` folder:
    -   `Structor.dll`: The main plugin logic.
    -   `Structor.addin`: The manifest file (automatically updated with the correct path).
    -   `Resources/`: Icons and assets.
    -   `installer/`: PowerShell scripts for client-side setup.
4.  Creates a **ZIP package** (`Structor-vX.Y.Z.zip`) ready for distribution.

### 2. Client-Side Installation

The ZIP package contains an `INSTALL.bat` file for an effortless one-click installation.

**Installation Steps for Clients:**
1.  Extract the ZIP.
2.  Double-click **`INSTALL.bat`**.
    -   Installs the manifest to `%APPDATA%\Autodesk\Revit\Addins\2026\`.
    -   Installs all DLLs and resources to `%APPDATA%\Autodesk\Revit\Addins\2026\Structor\`.
    -   **Preserves existing settings**: If `settings.json` exists (with user logins), it is NOT overwritten during updates.

---

## Uninstallation

To remove the plugin, the client should:
1.  Open the `installer/` folder in the installation directory.
2.  Run `Uninstall-Structor.ps1` with PowerShell.
    -   Alternatively, they can run `UNINSTALL.bat` from the root of the extracted ZIP.

---

## Summary

- **Total C# files:** 63
- **Commands:** 11 files
- **Queries:** 18 files
- **Services:** 6 files
- **UI:** 7 files
- **Core/Infrastructure:** 8 files
- **XAML files:** 3

---

## Threading Model

- **UI Thread:** WPF (ChatWindow/ChatPage)
- **Revit API Thread:** Idling event (synchronous)
- **HTTP Threads:** HttpClient (async)
- **Token Lock:** SemaphoreSlim prevents concurrent auth
- **Command Queue:** ConcurrentQueue<CommandRequest>

**Critical:** Never call Revit API from HTTP threads. All Revit operations must go through Idling event.

---

## Error Handling

1. **HTTP Errors:** Catch, log, display to user
2. **Auth Errors (401):** Clear tokens, re-login prompt
3. **Revit Errors:** Catch, return JSON error
4. **Validation:** Pre-validate inputs before Revit calls
5. **Timeouts:** 30s auth, 40s session, 300s requests
