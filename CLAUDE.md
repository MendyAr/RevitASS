# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

Structor is an AI-powered assistant for Autodesk Revit 2026 using Google Gemini 3 with ADK (Agent Development Kit). It consists of:
- **Server**: FastAPI Python backend deployed on Google Cloud Run
- **Client**: WPF C# plugin (.NET 8) for Revit 2026

For detailed documentation, see:
- `server.md` - Complete server documentation
- `client.md` - Complete client documentation

## Build & Development Commands

### Python Backend
```bash
cd server
pip install -r requirements.txt
python -m uvicorn app.main:app --reload --host 0.0.0.0 --port 8000

# Run tests
pytest server/tests/ -v --tb=short
pytest server/tests/test_imports.py -v  # Single test file
```

### C# Client (requires Revit 2026)
```bash
cd client
dotnet build Structor.csproj -c Debug
dotnet build Structor.csproj -c Release
```

### Cloud Run Deployment
```bash
cd server
docker build -t gcr.io/structor-10d26/structor-server .
docker push gcr.io/structor-10d26/structor-server
gcloud run deploy structor-server --image gcr.io/structor-10d26/structor-server --platform managed
```

## Architecture

```
User (Revit Engineer)
    ↓ Chat in WPF Dockable Pane
FastAPI Backend (Cloud Run)
    ↓ V3 Single LLM Pipeline
    ├─ Pinecone Tool Selection (0 LLM): top 30 tools via embedding
    ├─ Additive Domain Selection: domains grow per session (cache stability)
    └─ Single Gemini LLM (1 LLM call): function calling loop
    ↓ Tool Execution via Proxy Queue
C# Plugin (Idling Event)
    ↓
Revit API
```

## Agent System V3 (Single LLM with Pinecone)

**Location**: `server/app/agents_v3/`

### Pipeline Overview
1. **Pinecone Tool Selection** (0 LLM calls)
   - Embed query with Gemini (`gemini-embedding-001`, 3072 dimensions)
   - Search Pinecone for top 30 similar tools
   - Extract domains from selected tools

2. **Additive Domain Selection** (0 LLM calls)
   - Domains only grow per session (never shrink)
   - Enables ~80% cache hit rate with stable prefixes
   - Get ALL tools from active domains

3. **Single Gemini LLM** (1 LLM call)
   - Reuse chat session if domains unchanged
   - Handle function calling loop internally
   - Execute tools via proxy to Revit client

### Key Files
| File | Purpose |
|------|---------|
| `agents_v3/llm.py` | Main LLM orchestrator (StructorLLM) |
| `agents_v3/tool_selector.py` | Pinecone vector search |
| `agents_v3/conversation.py` | History with thought signatures |
| `agents_v3/prompts.py` | System prompts (EN/HE) |
| `agents_v3/pinecone/client.py` | Pinecone wrapper |

### Performance
- **LLM calls per task**: 1
- **Pinecone calls per task**: 1
- **Cache hit rate**: ~80% when domains stable
- **Tool execution timeout**: 60 seconds
- **Session timeout**: 60 minutes
- **Max cached chats**: 100 (LRU eviction)

## Tool Proxy Pattern

Tools are defined on server but execute in Revit client:

1. LLM calls tool → `ToolProxyManager.queue_tool_call()` (status=PENDING)
2. Client polls `GET /tasks/{id}/pending-calls` → returns pending tool calls
3. Client executes in Revit via `RevitCommandHandler` (Idling event)
4. Client submits `POST /tasks/{id}/tool-result` with result
5. `ToolProxyManager` unblocks agent, execution continues

**Key files**: `server/app/agents/tools.py`, `client/src/Services/TaskApiClient.cs`

## Server Structure

```
server/app/
├── main.py                 # FastAPI entry point
├── config.py               # Pydantic settings
├── dependencies.py         # Singletons (SessionManager, StructorLLM)
├── api/v1/endpoints/
│   ├── tasks.py            # Main task API (POST /tasks, polling, tool results)
│   ├── sessions.py         # Session creation/deletion
│   ├── conversations.py    # Chat history CRUD
│   ├── auth.py             # Revit license linking
│   └── feedback.py         # User feedback
├── agents_v3/              # V3 single LLM pipeline
├── agents/tools.py         # Tool proxy manager
├── tools/                  # 85 tool definitions
│   ├── queries/            # 41 read-only tools
│   └── commands/           # 44 write tools
├── db/
│   ├── dataconnect_repository.py  # Primary (PostgreSQL via GraphQL)
│   └── firebase_repository.py     # Legacy (Firestore)
└── core/
    ├── firebase_security.py  # Token verification
    └── middleware.py         # CORS, logging
```

## Client Structure

```
client/src/
├── Core/
│   ├── Application.cs      # IExternalApplication (Revit startup)
│   ├── Cache/ElementCache.cs  # Grids, levels, types caching
│   └── Configuration/AppSettings.cs  # Settings with DPAPI encryption
├── Commands/
│   ├── CommandFacade.cs    # 44 write operations aggregated
│   ├── RevitCommandHandler.cs  # Idling event queue
│   ├── Creation/           # WallCreator, FloorCreator, etc.
│   ├── Modification/       # ElementModifier, ElementCopier
│   ├── Deletion/           # ElementDeleter
│   └── View/               # ViewVisibilityManager, ViewCreator, ViewManager, ViewGraphicsManager
├── Queries/
│   ├── QueryFacade.cs      # 41 read operations (lazy init)
│   ├── Context/            # ProjectContext, Statistics
│   ├── Elements/           # ElementFinder, ElementDetails
│   ├── Listing/            # GridLister, LevelLister, TypeLister
│   ├── Walls/              # WallAnalyzer, WallOpenings
│   ├── Floors/             # FloorAnalyzer, FloorConnections
│   ├── Spatial/            # Volume, Distance, Overlap
│   └── Views/              # ViewLister, ViewDetailsProvider
├── Services/
│   ├── TaskApiClient.cs    # ADK Task API (polling)
│   ├── CloudApiClient.cs   # Legacy Chat API
│   ├── FirebaseAuthService.cs  # Firebase REST auth
│   └── FunctionRouting/
│       ├── FunctionRouter.cs   # Routes calls to facades
│       └── FunctionRegistry.cs # 85 function declarations
└── UI/
    ├── ChatPage.xaml.cs    # Dockable pane (primary)
    ├── ChatWindow.xaml.cs  # Modeless window (alternative)
    └── FirebaseLoginDialog.xaml.cs
```

## API Endpoints

| Endpoint | Purpose |
|----------|---------|
| `POST /api/v1/sessions` | Create session (returns session_id) |
| `DELETE /api/v1/sessions/{id}` | Delete session |
| `POST /api/v1/tasks` | Submit task → background V3 pipeline |
| `GET /api/v1/tasks/{id}` | Poll status (long-polling with `wait` param) |
| `GET /api/v1/tasks/{id}/pending-calls` | Get pending tool calls for client |
| `POST /api/v1/tasks/{id}/tool-result` | Submit tool execution result |
| `POST /api/v1/tasks/{id}/cancel` | Cancel running task |
| `POST /api/v1/tasks/{id}/confirm` | Confirm destructive action |
| `GET /api/v1/conversations` | List chat history |
| `GET /api/v1/conversations/{id}` | Get conversation + messages |
| `PATCH /api/v1/conversations/{id}` | Update title |
| `DELETE /api/v1/conversations/{id}` | Delete conversation |
| `POST /api/v1/conversations/{id}/resume` | Resume existing conversation |
| `POST /api/v1/auth/link-revit` | Link Autodesk license to Firebase user |
| `POST /api/v1/feedback` | Submit user feedback |

## Data Persistence

### Dual Database Strategy
- **Firebase Data Connect** (`dataconnect_repository.py`): Primary - PostgreSQL via GraphQL
- **Firebase Firestore** (`firebase_repository.py`): Legacy

### Database Tables
- **users**: Firebase Auth linked profiles, lifetime token usage
- **conversations**: Chat sessions with titles, token counts
- **messages**: Full message history with role, content, tokens
- **tasks**: Task execution tracking (status, result, error)

### Session vs Conversation
- `session_id`: In-memory UUID (ephemeral, 60-min TTL, LRU eviction at 100)
- `conversation_id`: Data Connect document ID (persistent)
- `get_conversation_id_from_session()` maps between them (recovers after restart)

## Configuration

### Server Environment (server/.env)
```env
# Gemini
GEMINI_API_KEY=<key>
GEMINI_MODEL=gemini-3-flash-preview

# Pinecone
PINECONE_API_KEY=<key>
PINECONE_INDEX_NAME=structor-index
EMBEDDING_MODEL=gemini-embedding-001
EMBEDDING_DIMENSIONALITY=3072
TOOL_SELECTOR_TOP_K=30

# Firebase
FIREBASE_PROJECT_ID=structor-10d26
FIREBASE_SERVICE_ACCOUNT_PATH=firebase-service-account.json

# Data Connect
DATA_CONNECT_LOCATION=us-central1
DATA_CONNECT_SERVICE_ID=structor

# Execution
TOOL_TIMEOUT_SECONDS=60
SESSION_TTL_MINUTES=60
MAX_SESSIONS=100
```

### Client (AppSettings.cs)
```json
{
  "CloudApiUrl": "https://structor-server-xxx.run.app",
  "FirebaseProjectId": "structor-10d26",
  "UseAgenticMode": true,
  "PreferredLanguage": "he",
  "RequestTimeoutSeconds": 300
}
```

## Tools System

### Organization
```
server/app/tools/
├── __init__.py       # ALL_TOOLS = QUERY_TOOLS + COMMAND_TOOLS
├── registry.py       # FunctionRegistry with domains
├── queries/          # 41 read-only tools
│   ├── elements/     # findElementsBetweenGrids, findElementsByCategory
│   ├── listing/      # listAllGrids, listAllLevels, listAllWallTypes
│   ├── walls/        # getWallsByType, analyzeWallOpenings
│   ├── floors/       # getFloorsByLevel, analyzeFloorConnections
│   ├── beams/        # findSlopedBeams
│   ├── spatial/      # calculateElementVolume, findOverlappingElements
│   ├── context/      # getProjectStatistics, getProjectContext
│   └── views/        # listViews, listViewTemplates, getActiveView, getViewProperties
└── commands/         # 44 write tools
    ├── creation/     # createWall, createDoor, createFloor
    ├── modification/ # modifyElementParameter, moveElement
    ├── deletion/     # deleteElement, deleteElementsByFilter
    └── view/         # visibility, creation, management, graphics (19 tools)
```

### Domains
`elements`, `walls`, `floors`, `beams`, `spatial`, `context`, `listing`, `creation`, `modification`, `deletion`, `view`

### Pinecone Sync (IMPORTANT)
**When adding, modifying, or removing tools, you MUST sync Pinecone:**
```bash
# Check sync status
python -m server.app.agents_v3.pinecone.sync --status

# Re-sync all tools (after adding/removing tools)
python -m server.app.agents_v3.pinecone.sync --all

# Sync a single tool (after modifying one tool)
python -m server.app.agents_v3.pinecone.sync --tool <tool_name>
```
Pinecone stores tool embeddings for vector search (tool selection). If not synced, new tools won't be discoverable by the LLM.

## Coding Conventions

### Python
- 4-space indentation, snake_case functions, PascalCase classes
- Pydantic models for all request/response schemas
- Async/await for all I/O operations
- Tool names must match between `server/app/tools/` and client `FunctionRegistry`

### C#
- 4-space indentation, PascalCase methods, camelCase fields
- Idling event for all Revit API write operations (not ExternalEvent)
- Facade pattern for aggregating operations
- ConcurrentQueue for thread-safe command queuing
- Never call Revit API from HTTP threads

## Authentication Flow

1. User opens ChatPage → check stored tokens (DPAPI encrypted)
2. No tokens → FirebaseLoginDialog → SignInWithEmailPasswordAsync
3. Tokens saved encrypted → Create API session
4. Token expiry → RefreshTokenAsync (before 2-min expiry)
5. 401 error → Clear tokens → Re-prompt login

## Threading Model

- **UI Thread**: WPF (ChatPage, ChatWindow)
- **Revit API Thread**: Idling event (synchronous, one command per cycle)
- **HTTP Threads**: HttpClient (async, thread-pool)
- **Command Queue**: ConcurrentQueue<CommandRequest>

**Critical**: Never call Revit API from HTTP threads. All operations must go through Idling event.

---

# ENGINEERING STANDARDS

## Architecture & Scale
- Scale-first architecture: design data structures, algorithms, databases, and network for 100k+ users from day one
- Production-grade code only - no shortcuts, no over-engineering, no technical debt
- Implement the optimal solution, not the easier one
- Use modern 2026 patterns, frameworks, and best practices

## Code Quality
- Priorities in order: security → scalability → efficiency → consistency → cost-efficiency → monetization potential
- Optimize all code - time complexity, space complexity, query performance
- Proper error handling with structured logging - no silent failures, no generic catch-alls
- Type-safe code with full validation at boundaries

## AI & Tools
- Always use parallel agents, MCP tools, plugins, skills, and web search when available
- Verify latest AI models and APIs before implementation - don't rely on training data alone
- Generic solutions only: prompts, algorithms, and logic must be language-agnostic and work universally

## Data & APIs
- Real APIs and services only - zero mock data, zero placeholder endpoints
- Test integrations with Postman/Insomnia before implementation
- Design for API versioning and backward compatibility

## Design & UX
- Exceptional design standards - work like top-tier company designers (Linear, Vercel, Stripe)
- Use modern, distinctive UI libraries - no generic AI-generated templates
- Mobile-first, accessible, performant interfaces

## Mindset
- Think like an entrepreneur building a product users will pay for
- Every feature should have a clear path to value
- For experimental features: validate concept → then scale infrastructure
- For revenue-critical features: production-grade from commit one

## What NOT To Do
- No fallback implementations that bypass intended functionality
- No locale-specific or hardcoded solutions for universal problems
- No "good enough" - either works correctly or doesn't ship
- No outdated dependencies or deprecated patterns

## Development Principles

- **NEVER build for MVP** - Always build for production. Every decision must ask: Is it scalable? Is it efficient? Is it safe? No shortcuts, no "we'll optimize later"
- **No fallbacks** - Features must work as designed, no simplified alternatives
- **No mock data** - Use real APIs and services, test with actual data
- **Best option only** - Implement the optimal solution, not the easier one
- **Always think PRODUCTION** - Avoid development shortcuts. Use native, production-ready solutions
- **Scale-first architecture** - Design data structures and algorithms for 100K+ users from day one. Consider Firestore costs, query performance, and memory efficiency
- **Use MCP & Plugins** - Always use available MCP servers and plugins (Firebase, Context7, etc.) for configuration, documentation, and API access
- **Current year is 2026** - Always use web search for latest API docs, SDK versions, and AI model names
- **AI Models** - Gemini 3 Flash (`gemini-3-flash-preview`) is the current model
- **Generic solutions only** - NEVER create language-specific or locale-specific solutions for generic problems. AI prompts, algorithms, and logic must be language-agnostic and work universally
