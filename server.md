# Structor Server Documentation

## Overview

Structor is an AI-powered assistant for Autodesk Revit 2026 using Google Gemini 3 with ADK (Agent Development Kit). The server is a FastAPI Python backend deployed on Google Cloud Run.

---

## Project Structure

```
server/
├── .gcloudignore                # Excludes secrets from deployment
├── requirements.txt              # Python dependencies
├── Dockerfile                    # Cloud Run deployment
├── firebase-service-account.json # Firebase credentials (EXCLUDED by .gcloudignore)
└── app/
    ├── main.py                   # FastAPI application entry point
    ├── config.py                 # Configuration (Pydantic Settings)
    ├── firebase_config.py        # Firebase Admin SDK initialization
    ├── dependencies.py           # Dependency injection (singletons)
    ├── api/
    │   └── v1/
    │       ├── router.py         # Route combiner
    │       └── endpoints/
    │           ├── health.py
    │           ├── sessions.py   # Session creation/deletion
    │           ├── tasks.py      # Main task API (V3 single LLM)
    │           ├── conversations.py # Chat history management
    │           ├── auth.py       # Revit license linking
    │           ├── chat.py       # DEPRECATED chat API
    │           └── feedback.py   # User feedback
    ├── core/
    │   ├── exceptions.py         # Exception handlers
    │   ├── middleware.py         # CORS, logging, etc.
    │   ├── request_context.py    # Request tracing
    │   └── firebase_security.py  # Token verification
    ├── db/
    │   ├── dataconnect_client.py      # GraphQL HTTP client
    │   ├── dataconnect_repository.py  # Data Connect ORM
    │   ├── firebase_repository.py     # Firestore legacy
    │   └── models.py                  # Pydantic models
    ├── models/
    │   ├── requests.py           # Request DTOs
    │   ├── responses.py          # Response DTOs
    │   ├── task_plan.py
    │   └── task_state.py
    ├── services/
    │   ├── session_manager.py    # In-memory session state
    │   ├── gemini_client.py      # Deprecated
    │   ├── prompt_builder.py
    │   ├── telemetry.py
    │   └── memory/
    ├── agents/
    │   └── tools.py              # Tool proxy manager (ADK)
    ├── agents_v3/
    │   ├── llm.py                # Main LLM orchestrator
    │   ├── tool_selector.py      # Pinecone vector search
    │   ├── conversation.py       # Conversation history manager
    │   ├── prompts.py            # System prompts (EN/HE)
    │   └── pinecone/
    │       └── client.py         # Pinecone wrapper
    └── tools/
        ├── __init__.py           # ALL_TOOLS combined list
        ├── registry.py           # FunctionRegistry
        ├── queries/              # Read-only tools (35+)
        │   ├── elements/         # Element finding
        │   ├── listing/          # List types
        │   ├── walls/            # Wall analysis
        │   ├── floors/           # Floor analysis
        │   ├── beams/            # Beam analysis
        │   ├── spatial/          # Volume, overlap, distance
        │   └── context/          # Project stats
        └── commands/             # Write operations (26+)
            ├── creation/         # Create walls, doors, etc.
            ├── modification/     # Move, rotate, copy, params
            ├── deletion/         # Delete single/bulk
            └── view/             # Visibility, selection
```

### Key File Counts
- **Python files**: 100+ (excluding venv)
- **Tool definitions**: 61 total (35 queries + 26 commands)
- **API endpoints**: 7 routers (health, sessions, tasks, conversations, auth, chat, feedback)
- **Database models**: Conversation, Message, Task, User, License, Device

---

## Architecture

### System Architecture (V3 - Single LLM)

```
User (Revit Plugin) sends message
        ↓
FastAPI Backend (POST /api/v1/tasks)
        ↓
Background Task Handler (async)
        ↓
V3 Agent System (Single LLM with Pinecone)
        ├─ 1. Pinecone Tool Selection (0 LLM calls)
        │      └─ Query embedding with Gemini
        │      └─ Search for top 30 similar tools
        │      └─ Extract domains from selected tools
        ├─ 2. Additive Domain Selection (0 LLM calls)
        │      └─ Domains only grow per session (stable prefix caching)
        │      └─ Get ALL tools from active domains
        │      └─ Maintain session_domains for cache hits
        ├─ 3. Single Gemini LLM with Function Calling (1 LLM call)
        │      └─ Reuse chat session if domains unchanged
        │      └─ Handle function calling loop
        │      └─ Execute tools via proxy to Revit
        └─ 4. Save to Data Connect
               └─ Store messages, tasks, token usage
        ↓
Tool Proxy Pattern
        ├─ Tool call queued (status=PENDING)
        ├─ Client polls GET /tasks/{id}/pending-calls
        ├─ Client executes in Revit via RevitCommandHandler
        ├─ Client submits result to POST /tasks/{id}/tool-result
        └─ LLM continues execution
        ↓
Revit Plugin executes
        ├─ QueryFacade (read-only, sync)
        └─ CommandFacade (write, async via Idling event)
```

### Performance Characteristics
- **LLM calls per task**: 1 (single Gemini call)
- **Pinecone calls per task**: 1 (top 30 tools selected)
- **Cache hit rate**: ~80% when domains stable
- **Tool execution timeout**: 60 seconds
- **Session timeout**: 60 minutes
- **Max cached chats**: 100 per LLM instance (LRU eviction)

---

## API Endpoints (v1)

### Health & Diagnostics
| Method | Endpoint | Purpose | Auth |
|--------|----------|---------|------|
| GET | `/health` | Health check | No |

### Sessions
| Method | Endpoint | Purpose | Auth |
|--------|----------|---------|------|
| POST | `/sessions` | Create new chat session | Firebase token |
| DELETE | `/sessions/{session_id}` | Delete session & cleanup | Firebase token |

### Tasks (Main API)
| Method | Endpoint | Purpose |
|--------|----------|---------|
| POST | `/tasks` | Submit user message |
| GET | `/tasks/{task_id}` | Poll task status |
| GET | `/tasks/{task_id}/pending-calls` | Get pending tool calls |
| POST | `/tasks/{task_id}/tool-result` | Submit tool result |
| POST | `/tasks/{task_id}/cancel` | Cancel running task |
| POST | `/tasks/{task_id}/confirm` | Confirm destructive action |
| GET | `/tasks/{task_id}/metrics` | Get execution metrics |

### Conversations (Chat History)
| Method | Endpoint | Purpose |
|--------|----------|---------|
| GET | `/conversations` | List user conversations |
| GET | `/conversations/{id}` | Get conversation + messages |
| PATCH | `/conversations/{id}` | Update title |
| DELETE | `/conversations/{id}` | Delete conversation |
| POST | `/conversations/{id}/resume` | Resume existing conversation |

### Authentication
| Method | Endpoint | Purpose |
|--------|----------|---------|
| POST | `/auth/link-revit` | Link Autodesk ID to Firebase account |

### Feedback
| Method | Endpoint | Purpose |
|--------|----------|---------|
| POST | `/feedback` | Submit user feedback |

---

## Agent System V3 (Single LLM Architecture)

### Location
`server/app/agents_v3/`

### Core Components

#### StructorLLM (llm.py)
Main LLM orchestrator with Pinecone tool selection and function calling.

**Key Features**:
- Pinecone tool selection: Query embedding → search top 30 tools
- Additive domain selection: Domains grow per session, never shrink
- LRU chat caching: 100 sessions max
- Low thinking level: Disabled extended thinking
- Automatic function calling: Disabled - handled via proxy

**Process Flow**:
```python
async def process(session_id, user_message, task_id, history, top_k_tools=30):
    # 1. Select tools via Pinecone embedding
    selected_tools = await tool_selector.select(user_message, top_k=30, history=history_texts)

    # 2. Apply additive domain selection
    session_tools, domains_changed = _get_session_tools(session_id, selected_tools)

    # 3. Get/create chat (reuse if domains unchanged)
    chat = _get_chat(session_id, session_tools, system_prompt, domains_changed, history)

    # 4. Send message & handle function calling loop
    response = chat.send_message(user_message)
    while _has_function_calls(response):
        tool_results = await _execute_tools(task_id, function_calls)
        response = chat.send_message(function_responses)

    # 5. Return final response + token usage
    return {"response": response_text, "function_calls": executed_functions, ...}
```

#### ToolSelector (tool_selector.py)
Select relevant tools using Pinecone vector search.

**Flow**:
1. Build context-aware query (include last 5 messages)
2. Embed query with Gemini (QUESTION_ANSWERING task type)
3. Search Pinecone for top K (default 30) similar tool embeddings
4. Return full tool declarations

#### ConversationManager (conversation.py)
Manage conversation history with thought signature preservation.

**Key Features**:
- Preserves Gemini 3 thought signatures (required for function calling)
- Serialization/deserialization for Data Connect storage
- In-memory history for current session

#### Prompts (prompts.py)
System prompts in English and Hebrew with:
- Tool usage instructions
- Safety guidelines for destructive operations
- Level/floor extraction in ANY language

#### Pinecone Integration (pinecone/client.py)
- Index: `structor-index`
- Dimension: 3072 (Gemini max)
- Metric: Cosine similarity
- Namespace: `tools`
- Embedding Model: `gemini-embedding-001`

---

## Tools System

### Tool Organization
Location: `server/app/tools/`

**Structure**:
```
tools/
├── __init__.py          # ALL_TOOLS = QUERY_TOOLS + COMMAND_TOOLS
├── registry.py          # FunctionRegistry (classification & metadata)
├── queries/
│   ├── elements/        # 5 tools
│   ├── listing/         # 8 tools
│   ├── walls/           # 6 tools
│   ├── floors/          # 7 tools
│   ├── beams/           # 1 tool
│   ├── spatial/         # 6 tools
│   └── context/         # 3 tools
└── commands/
    ├── creation/        # 10 tools
    ├── modification/    # 6 tools
    ├── deletion/        # 4 tools
    └── view/            # 8 tools
```

### Total Tools
- **Queries**: 35+ (read-only)
- **Commands**: 26+ (write operations)
- **Total**: 61+ tools

### FunctionRegistry (registry.py)

**Domains**: elements, walls, floors, beams, spatial, context, listing, creation, modification, deletion, view

**Methods**:
```python
FunctionRegistry.get_functions_by_type(FunctionType) -> Set[str]
FunctionRegistry.get_functions_by_domain(domain: str) -> Set[str]
FunctionRegistry.get_metadata(function_name: str) -> FunctionMetadata
FunctionRegistry.is_destructive(function_name: str) -> bool
```

---

## Database Layer

### Architecture
- **Primary**: Firebase Data Connect (GraphQL over HTTP to PostgreSQL)
- **Legacy**: Firestore (being phased out)

### Data Connect Repository (dataconnect_repository.py)

**Tables**:
1. **users** - User profiles linked to Firebase Auth
2. **conversations** - Chat sessions with titles
3. **messages** - Full message history
4. **tasks** - Task execution tracking
5. **user_preferences** - User settings

**Repository Methods**:

```python
# User
async def ensure_user_exists() -> dict
async def get_user() -> Optional[dict]
async def link_autodesk_account(autodesk_id, username) -> bool

# Conversations
async def create_conversation(title: str) -> Conversation
async def get_conversation(id: str) -> Optional[Conversation]
async def get_conversations(limit: int = 50) -> List[Conversation]
async def update_conversation_tokens(id: str, prompt_tokens, output_tokens, cached_tokens)

# Messages
async def create_message(conversation_id, role, content, task_id, tokens...) -> Message
async def get_messages(conversation_id: str, limit: int = 50) -> List[Message]

# Tasks
async def create_task(conversation_id: str, user_message: str) -> Task
async def get_task(id: str) -> Optional[Task]
async def update_task_status(id: str, status: TaskStatus, result_text=None, error=None) -> bool
```

### Models

**Enums**:
- `TaskStatus`: PENDING, PLANNING, EXECUTING, AWAITING_TOOL, COMPLETED, FAILED, CANCELLED
- `MessageRole`: USER, ASSISTANT, SYSTEM

**Core Models**: Conversation, Message, Task, User

---

## Authentication & Security

### Firebase Authentication Flow

```python
async def verify_firebase_token(credentials) -> Dict[str, Any]:
    """
    Verify Firebase ID token from Authorization: Bearer <token>.
    Returns decoded token claims with 'uid', 'email', etc.
    """
```

### Revit License Linking

**Endpoint**: POST `/auth/link-revit`

Prevents account sharing across multiple Revit licenses.

**Validation**:
1. Check Autodesk ID not already linked to different user
2. Check user not already linked to different Autodesk ID
3. Link account in Data Connect

---

## Configuration

### Environment Variables (.env)

```env
# Gemini API
GEMINI_API_KEY=<key>
GEMINI_MODEL=gemini-3-flash-preview

# Pinecone
PINECONE_API_KEY=<key>
PINECONE_INDEX_NAME=structor-index
EMBEDDING_MODEL=gemini-embedding-001
EMBEDDING_DIMENSIONALITY=3072
TOOL_SELECTOR_TOP_K=30

# Agent Execution
TOOL_TIMEOUT_SECONDS=60
CONTEXT_WINDOW_MESSAGES=10

# Server
HOST=0.0.0.0
PORT=8000
LOG_LEVEL=INFO

# Sessions
SESSION_TTL_MINUTES=60
MAX_SESSIONS=100

# Firebase
FIREBASE_PROJECT_ID=structor-10d26
FIREBASE_SERVICE_ACCOUNT_PATH=firebase-service-account.json

# Data Connect
DATA_CONNECT_LOCATION=us-central1
DATA_CONNECT_SERVICE_ID=structor
```

---

## Tool Proxy Pattern

Tools are defined on server but execute in Revit client:

1. LLM calls tool → `ToolProxyManager.queue_tool_call()` (status=PENDING)
2. Call queued in memory with unique `call_id`
3. Client polls `GET /tasks/{id}/pending-calls`
4. Client executes in Revit via RevitCommandHandler
5. Client submits `POST /tasks/{id}/tool-result`
6. `ToolProxyManager.submit_result()` signals completion
7. LLM continues execution

**Timeout**: 60 seconds for Revit operations

---

## Session Management

**Session Data**:
```python
@dataclass
class Session:
    session_id: str              # UUID
    project_context: str         # Revit project info
    preferred_language: str      # he/en
    conversation_history: List
    created_at: datetime
    last_activity: datetime
    device_id: Optional[str]     # Firebase user ID
    conversation_id: Optional[str]  # Data Connect conversation ID
```

**Features**:
- TTL: 60 minutes
- Max sessions: 100
- LRU eviction
- Background cleanup (every 5 min)

---

## Dependencies

### Core Dependencies (requirements.txt)

**Web Framework**:
- `fastapi==0.121.2`
- `uvicorn[standard]==0.40.0`

**Data Validation**:
- `pydantic==2.11.7`
- `pydantic-settings==2.10.1`

**AI/LLM**:
- `google-genai>=1.55.0` - Google Generative AI SDK (Gemini)
- `google-adk>=1.21.0` - Agent Development Kit

**Firebase**:
- `firebase-admin>=6.5.0`
- `google-cloud-firestore>=2.18.0`
- `PyJWT[crypto]>=2.10.1`

**Database**:
- `httpx>=0.28.0` - Async HTTP client
- `google-auth>=2.36.0`

**Vector Search**:
- `pinecone>=8.0.0`

**Python Version**: 3.9+

---

## Deployment

### 1. Prerequisites (Installation)

Before deploying, you must install and initialize the Google Cloud CLI:

1.  **Install:** Download the [Google Cloud CLI Installer](https://cloud.google.com/sdk/docs/install#windows).
2.  **Verify:** Open a new PowerShell window and run:
    ```powershell
    gcloud --version
    ```
    *(If you get an error, the SDK is not installed or your PATH is not updated.)*
3.  **Initialize:** Log in to your account:
    ```powershell
    gcloud init
    ```
    Select your project: `structor-10d26`.

### 2. Cloud Run Deployment (The Modern Way)

We use the direct **`--source`** deployment. Google Cloud Build will automatically build the container and deploy it in one step.

```powershell
cd server

# For Israel (Fastest for local users - me-west1)
gcloud run deploy structor-server `
  --source . `
  --region me-west1 `
  --platform managed `
  --allow-unauthenticated

# For USA (Free Tier eligible - us-central1)
gcloud run deploy structor-server `
  --source . `
  --region us-central1 `
  --platform managed `
  --allow-unauthenticated
```

**What happens during deployment?**
1. **Packaging**: Your code is sent to Google Cloud (honoring `.gcloudignore`).
2. **Building**: A Docker image is built automatically using your `Dockerfile`.
3. **Traffic Shift**: 100% of traffic is automatically routed to the new version.
4. **Auto-Start**: The server **automatically starts** as soon as the deployment finishes.

### 3. Managing API Keys & Secrets

> **IMPORTANT: Secrets are NOT stored in your code.**
> Your `.env` file is ignored during deployment for security.

**How are keys preserved?**
Google Cloud Run **preserves** your environment variables and secret mappings between deployments. When you deploy a new version, it automatically inherits the settings from the previous one.

**How to update them:**
1. Go to **Cloud Run** in the Google Cloud Console.
2. Select the `structor-server` service.
3. Click **Edit & Deploy New Revision**.
4. Go to the **Variables & Secrets** tab to update values.

### 4. Handling `firebase-service-account.json`
This file is added to `.gcloudignore`. 
*   **Why?** You should not upload keys directly into the container image.
*   **Production:** Cloud Run uses **Application Default Credentials (ADC)**. It will automatically use the permissions of the service account assigned to the Cloud Run service itself.

### 5. Verification
Verify the server is running by visiting your Cloud Run URL's health endpoint:
`https://your-server-url.a.run.app/health`

It should return: `{"status": "healthy"}`


---

## Key Implementation Notes

### Token Management
- **Prompt caching**: Implicit with Gemini 3 + additive domains
- **Token counting**: Via `response.usage_metadata`
- **User limits**: Tracked in `users.lifetime_tokens`

### Error Handling
- System prompt instructs: "Check tool results for ERROR messages"
- Tools return "ERROR: ..." on failure
- Safety layer prevents destructive operations without confirmation

### Language Support
- `SYSTEM_PROMPT`: English
- `SYSTEM_PROMPT_HEBREW`: Hebrew
- Selected via `session.preferred_language`

### Performance Optimization
- Pinecone embedding: 1 call per task
- Additive domains: Stable prefix → ~80% cache hit
- Session reuse: Same domains = same chat
- Async/await: Non-blocking I/O

### Scaling Considerations
- Max sessions: 100 (LRU eviction)
- Max cached chats: 100 per LLM instance
- Data Connect: Scalable PostgreSQL
- Pinecone: Serverless auto-scaling
- Tool execution: 60-second timeout
