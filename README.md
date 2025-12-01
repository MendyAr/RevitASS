# Revit AI Assistant 🤖

AI-powered assistant for Autodesk Revit 2026 using Google Gemini 3 Pro Preview.

## Architecture

```
User (Engineer)
  ↓ Chat in WPF Window
Python MCP Server (localhost:8765)
  ↓ Gemini API with Function Calling
  ↓ WebSocket to Revit Plugin
C# Revit Plugin (.NET 8)
  ↓ ExternalEvent for safe execution
Revit API (queries + commands)
```

## Features

### Query Functions (Read-only)
- ✅ Find elements between grids
- ✅ Find elements by category
- ✅ Find elements by level
- ✅ Get element details
- ✅ List all grids

### Command Functions (Write operations)
- ✅ Create wall between grids
- ✅ Modify element parameters
- ✅ Delete elements
- ✅ Move elements in 3D space

## Local Testing Setup

### Prerequisites
1. **Python 3.9+** installed
2. **Autodesk Revit 2026** installed
3. **.NET 8 SDK** installed
4. **Gemini API Key** (already configured in `mcp-server/config.py`)

### Step 1: Start Python MCP Server

```bash
cd c:\RevitAss\mcp-server

# Install dependencies (first time only)
pip install -r requirements.txt

# Start the server
python websocket_server.py
```

You should see:
```
INFO:__main__:MCP WebSocket Server started on ws://localhost:8765
```

### Step 2: Build Revit Plugin

⚠️ **IMPORTANT**: Close Revit completely before building!

```bash
cd c:\RevitAss

# Build the plugin
dotnet build RevitGeminiChat_NET8.csproj --configuration Debug
```

### Step 3: Install Revit Add-in

The add-in manifest is already installed at:
```
C:\ProgramData\Autodesk\Revit\Addins\2026\RevitGeminiChat.addin
```

It points to:
```
C:\RevitAss\bin\Debug\RevitGeminiChat_NET8.dll
```

### Step 4: Launch Revit

1. Open **Autodesk Revit 2026**
2. Open a project with grids, walls, and levels (or create a new one with some grids)
3. Go to **Add-Ins** tab → **Revit Gemini Chat** button
4. The chat window will open and connect to MCP server

## Testing Scenarios

### Test 1: Connection Test
**Expected**: Chat window shows:
- ✅ Connected to MCP server!
- ✅ Ready! You can now chat with your Revit project.

### Test 2: Query - List Grids
**User message**: "List all grids in the project"

**Expected**: AI responds with list of grid names (e.g., "E2", "E3", "A", "B")

### Test 3: Query - Find Elements Between Grids
**User message**: "Find all walls between grids E2 and E3 on Level 1"

**Expected**: AI calls `findElementsBetweenGrids` function and responds with:
- Element count
- Element details (ID, category, type)

### Test 4: Command - Create Wall
**User message**: "Create a wall from grid A to grid B on Level 1 with height 3000mm"

**Expected**:
- AI calls `createWall` function
- ExternalEvent executes in Revit
- Wall is created in the project
- AI responds with confirmation: "✅ Wall created successfully..."

### Test 5: Command - Modify Element
1. Select an element in Revit
2. **User message**: "Change the Comments parameter to 'AI Created Wall'"

**Expected**:
- AI calls `modifyElementParameter`
- Parameter is updated
- Confirmation message

## Project Structure

```
c:\RevitAss\
├── mcp-server/                     # Python MCP Server
│   ├── config.py                   # Configuration (API keys, ports)
│   ├── gemini_client.py            # Gemini API integration
│   ├── websocket_server.py         # WebSocket server (main)
│   ├── requirements.txt            # Python dependencies
│   └── tools/
│       ├── query_tools.py          # Query function declarations
│       └── command_tools.py        # Command function declarations
│
├── Network/                        # Networking components
│   └── WebSocketClient.cs          # C# WebSocket client
│
├── Commands/                       # Revit command execution
│   ├── CommandExecutor.cs          # Executes Revit API commands
│   └── RevitCommandHandler.cs      # ExternalEvent handler
│
├── RevitContextProvider.cs         # Provides project context & queries
├── ChatWindow.xaml                 # Chat UI
├── ChatWindow.xaml.cs              # Chat logic with WebSocket
├── Command.cs                      # Revit add-in entry point
├── RevitGeminiChat_NET8.csproj     # .NET 8 project file
└── README.md                       # This file

└── OldFiles/                       # Deprecated files
    └── GeminiService.cs            # Old direct API calls (replaced by WebSocket)
```

## Configuration

### Gemini API Key
Located in: `mcp-server/config.py`

```python
GEMINI_API_KEY: str = "AIzaSyAHEYzqnkuwMQxfAP_AGGuFEppDKCXGCgA"
GEMINI_MODEL: str = "gemini-3-pro-preview"
```

### WebSocket Server
```python
HOST: str = "localhost"
PORT: int = 8765
```

## Troubleshooting

### Issue: "Failed to connect to MCP server"
**Solution**:
1. Ensure Python server is running on `localhost:8765`
2. Check no firewall is blocking the connection
3. Verify `websocket_server.py` is running without errors

### Issue: "The file is locked by Autodesk Revit"
**Solution**: Close Revit completely before rebuilding the plugin

### Issue: "Command functions not working"
**Solution**: Ensure ExternalEvent is properly initialized in `Command.cs`

### Issue: Python dependencies error
**Solution**:
```bash
pip install --upgrade google-generativeai websockets pydantic python-dotenv pydantic-settings
```

### Issue: `AttributeError: module 'google.generativeai' has no attribute 'protos'`
**Solution**: This has been fixed in `gemini_client.py`. Now uses `google.ai.generativelanguage as glm` instead of `genai.protos`.

### Issue: WebSocket deprecation warnings
**Solution**: This has been fixed in `websocket_server.py`. Make sure you have the latest version (removed WebSocketServerProtocol type hints).

## Development Status

### ✅ Completed
- [x] Python MCP Server with Gemini integration
- [x] WebSocket communication (Python ↔ C#)
- [x] C# Revit Plugin with WebSocket client
- [x] ExternalEvent system for safe Revit operations
- [x] Query tools (5 functions)
- [x] Command tools (4 functions)
- [x] ChatWindow UI with modern design
- [x] Function calling loop

### 🚧 Next Steps (After Local Testing)
- [ ] Cloud deployment (AWS/Azure)
- [ ] User authentication
- [ ] Autodesk Forge/APS licensing integration
- [ ] Autodesk App Store submission
- [ ] Production-grade error handling
- [ ] Logging and monitoring
- [ ] Multi-language support (Hebrew/English)

## Notes

- **Local MVP Focus**: This version is designed for local testing with perfect functionality
- **Cloud Deployment**: Will be implemented after confirming local testing works perfectly
- **API Costs**: Currently using developer's Gemini API key (not for production)
- **Revit Version**: Requires Revit 2026 (.NET 8)

## Contact

For issues or questions, contact the development team.

---

**Built with ❤️ for Revit Engineers**
