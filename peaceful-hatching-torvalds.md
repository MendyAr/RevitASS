# Production-Ready Refactoring Plan: Structor AI Assistant

## Overview

Migrate from localhost WebSocket architecture to cloud HTTPS REST API.

**Current:** `Revit (C#) ←WebSocket localhost:8765→ Python Server → Gemini API`

**Target:** `Revit (C#) ←HTTPS→ Cloud FastAPI Server (AWS/Azure/GCP) → Gemini API`

## User Decisions
- **Cloud Provider:** AWS / Azure / GCP (production-grade)
- **AI Provider:** Gemini (default, single provider for now)
- **Project Structure:** Monorepo with reorganized folders
- **Old mcp-server:** DELETE after migration

---

## 1. New Project Structure

### Python Cloud Server (NEW: `structor-cloud/`)

```
structor-cloud/
├── app/
│   ├── __init__.py
│   ├── main.py                      # FastAPI entry point
│   ├── config.py                    # Environment-based settings
│   ├── dependencies.py              # Dependency injection
│   │
│   ├── api/v1/
│   │   ├── router.py                # API version router
│   │   └── endpoints/
│   │       ├── chat.py              # POST /message, /function-response, /cancel
│   │       ├── sessions.py          # POST /sessions, DELETE /sessions/{id}
│   │       └── health.py            # GET /health
│   │
│   ├── core/
│   │   ├── security.py              # API key validation
│   │   ├── exceptions.py            # Custom error handlers
│   │   └── middleware.py            # CORS, logging
│   │
│   ├── services/
│   │   ├── ai_client.py             # Abstract AI interface
│   │   ├── claude_client.py         # Claude/Anthropic implementation
│   │   ├── gemini_client.py         # Gemini implementation
│   │   └── session_manager.py       # In-memory session storage
│   │
│   ├── models/
│   │   ├── requests.py              # Pydantic request DTOs
│   │   └── responses.py             # Pydantic response DTOs
│   │
│   └── tools/                       # Migrated from mcp-server/tools/
│       ├── __init__.py
│       ├── registry.py              # Centralized tool registry
│       ├── queries/                 # 21 query tools (unchanged)
│       └── commands/                # 19 command tools (unchanged)
│
├── requirements.txt
├── Dockerfile
├── railway.toml
└── .env.example
```

### C# Revit Add-in (Refactored)

```
src/
├── Services/
│   ├── CloudApiClient.cs            # NEW - replaces WebSocketClient
│   └── FunctionRouting/             # (unchanged)
│
├── Core/
│   └── Configuration/
│       └── AppSettings.cs           # NEW - settings management
│
├── Commands/                        # (unchanged - all 9 files)
├── Queries/                         # (unchanged - all 18 files)
└── UI/
    ├── ChatWindow.xaml.cs           # MODIFIED - HTTP instead of WebSocket
    └── Components/                  # (unchanged)
```

---

## 2. API Endpoints Design

### Base URL
- Production: `https://structor-api.railway.app/api/v1`
- Development: `http://localhost:8000/api/v1`

### Authentication
All endpoints require header: `X-API-Key: sk_structor_xxxx`

### Endpoints

| Method | Endpoint | Purpose |
|--------|----------|---------|
| GET | `/health` | Health check |
| POST | `/sessions` | Create session with project context |
| DELETE | `/sessions/{id}` | Close session |
| POST | `/chat/message` | Send user message |
| POST | `/chat/function-response` | Return function result to AI |
| POST | `/chat/cancel` | Cancel pending request |

### Request/Response Examples

**Create Session:**
```json
POST /sessions
{
  "project_context": "Project: Building A\nLevels: L1, L2...",
  "preferred_language": "he",
  "ai_provider": "claude"
}
→ { "session_id": "uuid", "expires_at": "..." }
```

**Send Message:**
```json
POST /chat/message
{
  "session_id": "uuid",
  "message": "כמה קירות יש בקומה 1?",
  "image_base64": null
}
→ { "type": "function_call", "request_id": "uuid",
    "function_name": "getWallsByType", "function_args": {...} }
```

**Function Response:**
```json
POST /chat/function-response
{
  "session_id": "uuid",
  "request_id": "uuid",
  "function_name": "getWallsByType",
  "result": "{\"count\": 15, ...}"
}
→ { "type": "text", "content": "יש 15 קירות בקומה 1" }
```

---

## 3. Files to Create/Modify/Delete

### Python Side

| Action | File | Notes |
|--------|------|-------|
| CREATE | `structor-cloud/` (entire folder) | New FastAPI project |
| MIGRATE | `mcp-server/tools/*` | Copy to `structor-cloud/app/tools/` |
| DELETE | `mcp-server/` (entire folder) | After migration complete |

### C# Side

| Action | File | Notes |
|--------|------|-------|
| CREATE | `src/Services/CloudApiClient.cs` | HTTP client (replaces WebSocket) |
| CREATE | `src/Core/Configuration/AppSettings.cs` | Settings management |
| MODIFY | `src/UI/ChatWindow.xaml.cs` | Use CloudApiClient |
| DELETE | `src/Services/WebSocketClient.cs` | Replaced |
| DELETE | `src/Services/GeminiService.cs` | AI in cloud now |

---

## 4. Key Implementation Details

### 4.1 Session Manager (In-Memory)

```python
@dataclass
class Session:
    session_id: str
    project_context: str
    preferred_language: str
    ai_provider: str
    conversation_history: List[Message]
    created_at: datetime
    last_activity: datetime
    is_cancelled: bool = False

class SessionManager:
    _sessions: Dict[str, Session] = {}
    _ttl = timedelta(minutes=60)
    _max_sessions = 100

    # Auto-cleanup expired sessions every 5 minutes
    # LRU eviction when max_sessions reached
```

### 4.2 AI Client Interface

```python
class AIClient(ABC):
    @abstractmethod
    async def send_message(self, message, history, system_prompt, tools, image) -> Response

    @abstractmethod
    async def send_function_response(self, fn_name, fn_result, history, ...) -> Response
```

Implementations: `ClaudeClient`, `GeminiClient`

### 4.3 CloudApiClient (C#)

```csharp
public class CloudApiClient : IDisposable
{
    public async Task<bool> CreateSessionAsync(string projectContext, string language, string aiProvider)
    public async Task<ChatResponse> SendMessageAsync(string message, string imageBase64, CancellationToken ct)
    public async Task<ChatResponse> SendFunctionResponseAsync(string functionName, string result, CancellationToken ct)
    public async Task CancelAsync()
    public async Task DisconnectAsync()
}
```

### 4.4 ChatWindow Flow Change

```
BEFORE (WebSocket):
1. Connect WebSocket
2. Send init message
3. Receive function_call → execute → send function_response → receive next
4. Event-driven (async receive loop)

AFTER (HTTP):
1. POST /sessions (create)
2. POST /chat/message
3. If function_call: execute locally → POST /chat/function-response → loop
4. Request-response (await each call)
```

---

## 5. Configuration

### Environment Variables (.env)

```env
# AI Provider Keys (REQUIRED)
CLAUDE_API_KEY=sk-ant-xxxx
GEMINI_API_KEY=AIzaSyxxxx

# Client Authentication
STRUCTOR_API_KEY=sk_structor_xxxx

# AI Settings
DEFAULT_AI_PROVIDER=claude
CLAUDE_MODEL=claude-sonnet-4-20250514
GEMINI_MODEL=gemini-2.5-flash

# Server
HOST=0.0.0.0
PORT=8000

# Sessions
SESSION_TTL_MINUTES=60
MAX_SESSIONS=100
```

### C# Settings File (`%AppData%/Structor/settings.json`)

```json
{
  "CloudApiUrl": "https://structor-api.railway.app",
  "ApiKey": "sk_structor_xxxx",
  "PreferredLanguage": "he",
  "AiProvider": "claude"
}
```

---

## 6. Deployment

### Railway (Recommended)

```toml
# railway.toml
[build]
builder = "nixpacks"

[deploy]
startCommand = "uvicorn app.main:app --host 0.0.0.0 --port $PORT"
healthcheckPath = "/api/v1/health"
```

### Requirements

```
fastapi==0.109.0
uvicorn[standard]==0.27.0
pydantic==2.5.3
pydantic-settings==2.1.0
anthropic==0.40.0
google-genai==0.3.0
python-multipart==0.0.6
```

---

## 7. Implementation Phases

### Phase 1: Cloud Server
1. Create `structor-cloud/` project structure
2. Implement `config.py` with environment variables
3. Implement `session_manager.py` (in-memory)
4. Implement `ai_client.py` interface + `claude_client.py`
5. Implement API endpoints (`sessions.py`, `chat.py`, `health.py`)
6. Migrate tool definitions from `mcp-server/tools/`
7. Add security middleware (API key auth)
8. Test locally with curl/Postman

### Phase 2: C# Client
1. Create `CloudApiClient.cs`
2. Create `AppSettings.cs`
3. Modify `ChatWindow.xaml.cs` to use HTTP
4. Test against local cloud server
5. Delete `WebSocketClient.cs` and `GeminiService.cs`

### Phase 3: Deploy & Test
1. Deploy to Railway
2. Configure environment variables
3. Update C# settings to production URL
4. End-to-end testing
5. Delete old `mcp-server/` folder

---

## 8. Security Measures

1. **API Key in Cloud Only** - Claude/Gemini keys never leave server
2. **Client Authentication** - X-API-Key header required on all requests
3. **No Hardcoded Secrets** - All keys from environment variables
4. **HTTPS Only** - TLS encryption in transit
5. **Session TTL** - Auto-expire inactive sessions
6. **Rate Limiting** - Optional (can add later)

---

## 9. Critical Files Summary

| Priority | File | Why Critical |
|----------|------|--------------|
| 1 | `structor-cloud/app/services/claude_client.py` | Core AI integration |
| 2 | `structor-cloud/app/api/v1/endpoints/chat.py` | Main chat flow |
| 3 | `structor-cloud/app/services/session_manager.py` | State management |
| 4 | `src/Services/CloudApiClient.cs` | New C# HTTP client |
| 5 | `src/UI/ChatWindow.xaml.cs` | UI integration |

---

## 10. What Stays Unchanged

- All 40 tool definitions (queries + commands)
- `FunctionRouter.cs` and `FunctionRegistry.cs`
- `QueryFacade.cs` and all query providers
- `CommandFacade.cs` and all command handlers
- `RevitCommandHandler.cs` (Idling queue)
- `ElementCache.cs` and helpers
- UI components (MessageDisplay, ImageHandler, etc.)
- Hebrew RTL support
