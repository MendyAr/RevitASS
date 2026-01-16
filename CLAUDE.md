# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

Structor is an AI-powered assistant for Autodesk Revit 2026 using Google Gemini 3 with ADK (Agent Development Kit). It consists of:
- **Server**: FastAPI Python backend deployed on Google Cloud Run
- **Client**: WPF C# plugin (.NET 8) for Revit 2026

## Build & Development Commands

### Python Backend
```bash
cd server
pip install -r requirements.txt
python -m uvicorn app.main:app --reload --host 0.0.0.0 --port 8000

# Run tests
pytest server/tests/ -v --tb=short
pytest server/tests/test_imports.py -v  # Single test file

# Generate tool embeddings (required for V2 agent)
python -m server.app.agents_v2.embeddings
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
    ↓ Chat in WPF Window
FastAPI Backend (Cloud Run)
    ↓ V2 3-Stage Pipeline
    ├─ Classifier (1 LLM): mode=ANSWER|ACTION|MIXED
    ├─ ToolSelector (0 LLM): domain filter + embeddings
    └─ Executor (1 LLM): dynamic agent with filtered tools
    ↓ Tool Execution via Proxy Queue
C# Plugin (Idling Event)
    ↓
Revit API
```

## Agent System V2 (3-Stage Pipeline)

**Location**: `server/app/agents_v2/`

### Stage 1: Classifier (1 LLM call)
- Determines mode: `ANSWER` (no tools), `ACTION` (tools needed), `MIXED` (answer + tools)
- Extracts domain tags for tool filtering: `elements`, `walls`, `floors`, `spatial`, `context`, `listing`, `creation`, `modification`, `deletion`, `view`
- Detects language (en/he), destructive operations, clarification needs

### Stage 2: Tool Selector (0 LLM calls)
- Domain filter reduces 61 → ~15-20 tools via `FunctionRegistry.get_functions_by_domain()`
- Embedding similarity (Gemini) ranks tools by intent match
- Returns top 15 tools for executor
- Pre-computed embeddings loaded from `data/tool_embeddings.json`

### Stage 3: Executor (1 LLM call)
- ADK `LlmAgent` with only filtered tools
- Multi-step execution with data passing between steps
- Tools proxy to client via `ToolProxyManager`

### Safety Layer (0 LLM calls)
- Deterministic rules, no LLM reasoning
- Destructive operations → inject `dryRun=true` first
- User confirms → re-execute with `is_confirmed=true`

## Tool Proxy Pattern

Tools are defined on server but execute in Revit client:

1. ADK agent calls tool → `ToolProxyManager.queue_tool_call()` queues with `status=PENDING`
2. Client polls `GET /tasks/{id}/pending-calls` → returns pending tool calls
3. Client executes in Revit via `RevitCommandHandler` (Idling event)
4. Client submits `POST /tasks/{id}/tool-result` with result
5. `ToolProxyManager` unblocks agent, execution continues

**Key files**: `server/app/agents/tools.py`, `client/src/Services/TaskApiClient.cs`

## Client Architecture

### Facade Pattern
- **QueryFacade** (`client/src/Queries/QueryFacade.cs`): 35+ read-only operations
- **CommandFacade** (`client/src/Commands/CommandFacade.cs`): 26+ write operations

### Function Routing
- **FunctionRouter** (`client/src/Services/FunctionRouting/`): Routes tool calls
  - Query functions → execute synchronously via QueryFacade
  - Command functions → queue async via `RevitCommandHandler.ExecuteCommandAsync()`

### RevitCommandHandler
- Uses **Idling event** (faster than ExternalEvent) for command execution
- `ConcurrentQueue<CommandRequest>` for async queuing
- Processes one request per Idle cycle

## Data Persistence

### Dual Database Strategy
- **Firebase Firestore** (`server/app/db/firebase_repository.py`): Legacy
- **Firebase Data Connect** (`server/app/db/dataconnect_repository.py`): Production (PostgreSQL via GraphQL)

Selection: `settings.is_dataconnect_configured()` determines which repository to use.

### Session vs Conversation
- `session_id`: In-memory UUID (ephemeral, 60-min TTL)
- `conversation_id`: Firestore/DataConnect document ID (persistent)
- `get_conversation_id_from_session()` maps between them

## API Endpoints

| Endpoint | Purpose |
|----------|---------|
| `POST /api/v1/sessions` | Create session (returns session_id) |
| `POST /api/v1/tasks` | Submit task → background V2 pipeline (45s timeout) |
| `GET /api/v1/tasks/{id}?wait=10` | Poll status with long-polling (30s max) |
| `GET /api/v1/tasks/{id}/pending-calls` | Get pending tool calls for client |
| `POST /api/v1/tasks/{id}/tool-result` | Submit tool execution result |
| `GET /api/v1/conversations` | List chat history |
| `POST /api/v1/conversations/{id}/resume` | Resume existing conversation |
| `POST /api/v1/auth/link-revit` | Link Autodesk license to Firebase user |

## Configuration

### Server Environment (server/.env)
```env
GEMINI_API_KEY=<key>
GEMINI_MODEL=gemini-3-flash-preview
FIREBASE_PROJECT_ID=structor-10d26
FIREBASE_SERVICE_ACCOUNT_PATH=firebase-service-account.json
DATA_CONNECT_LOCATION=us-central1
DATA_CONNECT_SERVICE_ID=structor
```

### Client (AppSettings.cs)
Configure `CloudApiUrl`, `FirebaseApiKey`, `FirebaseProjectId` for production endpoint.

## Key Directories

| Path | Purpose |
|------|---------|
| `server/app/agents_v2/` | V2 3-stage pipeline (classifier, tool_selector, executor, safety) |
| `server/app/agents/tools.py` | Tool proxy manager for client execution |
| `server/app/tools/` | 61 tool definitions (queries/, commands/, registry.py) |
| `server/app/api/v1/endpoints/tasks.py` | Main task API with background execution |
| `server/app/db/` | Repository layer (Firestore + Data Connect) |
| `client/src/Commands/` | Revit write operations (Creation/, Modification/, Deletion/) |
| `client/src/Queries/` | Revit read operations (Elements/, Walls/, Floors/, Spatial/) |
| `client/src/Services/FunctionRouting/` | Routes server tool calls to Revit operations |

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
