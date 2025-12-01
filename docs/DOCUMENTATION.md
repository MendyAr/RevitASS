# Revit AI Assistant - Complete Documentation

> **Version**: 1.0.0-local-mvp
> **Last Updated**: 2025-11-26
> **Status**: Ready for Testing

---

## Table of Contents

1. [Overview](#overview)
2. [Architecture](#architecture)
3. [Project Structure](#project-structure)
4. [Components](#components)
5. [Message Flow](#message-flow)
6. [Functions Reference](#functions-reference)
7. [Quick Start](#quick-start)
8. [Testing Guide](#testing-guide)
9. [Roadmap](#roadmap)

---

## Overview

AI-powered assistant for Autodesk Revit 2026 using Google Gemini 3 Pro Preview with MCP (Model Context Protocol) architecture.

### Key Features

- Natural language chat with Revit project
- Find elements by grid references
- Create, modify, delete, and move elements via chat
- Thread-safe operations using ExternalEvent
- Real-time WebSocket communication

### Technology Stack

| Component | Technology |
|-----------|------------|
| Frontend | WPF (.NET 8) |
| Backend | Python 3.9+ (asyncio) |
| AI | Google Gemini 3 Pro Preview |
| Protocol | WebSocket (MCP) |
| BIM | Revit API 2026 |

---

## Architecture

```
+------------------+
|  User (Engineer) |
+--------+---------+
         | Chat in WPF
         v
+-------------------------+
|  ChatWindow.xaml.cs     |
|  (.NET 8 WPF)           |
+--------+----------------+
         | WebSocket
         | localhost:8765
         v
+-------------------------+
|  websocket_server.py    |
|  (Python MCP Server)    |
+--------+----------------+
         | Gemini API
         | Function Calling
         v
+-------------------------+
|  Gemini 3 Pro Preview   |
|  (Google AI)            |
+--------+----------------+
         | Function Request
         v
+-------------------------+
|  Revit API 2026         |
|  Query: Direct          |
|  Command: ExternalEvent |
+-------------------------+
```

### Key Architectural Decisions

| Decision | Reason |
|----------|--------|
| WebSocket over Direct API | Separation of concerns, scalability, MCP standard |
| ExternalEvent | Thread safety, transaction safety, non-blocking UI |
| Python for MCP Server | Better AI SDK, async support, faster iteration |

---

## Project Structure

```
RevitAss/
|
+-- src/                        # C# Source Code
|   +-- UI/                     # WPF User Interface
|   |   +-- ChatWindow.xaml     # Chat window layout
|   |   +-- ChatWindow.xaml.cs  # Chat window logic
|   |
|   +-- Services/               # External Services
|   |   +-- GeminiService.cs    # Gemini API (legacy)
|   |   +-- WebSocketClient.cs  # WebSocket client
|   |
|   +-- Core/                   # Core Logic
|   |   +-- Command.cs          # Entry point
|   |   +-- RevitContextProvider.cs  # Query functions
|   |
|   +-- Commands/               # Revit Commands
|       +-- CommandExecutor.cs  # Execute Revit API
|       +-- RevitCommandHandler.cs  # ExternalEvent handler
|
+-- mcp-server/                 # Python MCP Server
|   +-- tools/                  # Function declarations
|   |   +-- query_tools.py      # 5 query functions
|   |   +-- command_tools.py    # 4 command functions
|   |   +-- __init__.py
|   |
|   +-- config.py               # Settings
|   +-- gemini_client.py        # Gemini integration
|   +-- websocket_server.py     # Main server
|   +-- requirements.txt        # Dependencies
|   +-- start_server.bat        # Quick start
|
+-- docs/                       # Documentation
|   +-- DOCUMENTATION.md        # This file
|   +-- GeminiGuide/            # Gemini API reference
|
+-- Properties/                 # Assembly info
+-- .gitignore                  # Git ignore rules
+-- README.md                   # Quick start guide
+-- RevitGeminiChat.addin       # Revit add-in manifest
+-- RevitGeminiChat_NET8.csproj # Project file
+-- RevitAss.sln                # Solution file
```

---

## Components

### Python MCP Server (`mcp-server/`)

| File | Purpose |
|------|---------|
| `config.py` | API key, model, WebSocket port |
| `gemini_client.py` | Gemini API integration, function calling |
| `websocket_server.py` | WebSocket server, message routing |
| `tools/query_tools.py` | 5 query function declarations |
| `tools/command_tools.py` | 4 command function declarations |

### C# Revit Plugin (`src/`)

| File | Purpose |
|------|---------|
| `UI/ChatWindow.xaml` | Chat window UI layout |
| `UI/ChatWindow.xaml.cs` | WebSocket events, function routing |
| `Core/Command.cs` | Plugin entry point, ExternalEvent setup |
| `Core/RevitContextProvider.cs` | Query functions implementation |
| `Commands/CommandExecutor.cs` | Create, modify, delete, move elements |
| `Commands/RevitCommandHandler.cs` | ExternalEvent handler |
| `Services/WebSocketClient.cs` | WebSocket client |

---

## Message Flow

### Initialization Flow

```
1. User clicks "Revit Gemini Chat" button
2. Command.cs creates ChatWindow with ExternalEvent
3. ChatWindow connects to ws://localhost:8765
4. OnConnected: Send init message with project context
5. Python server: Initialize Gemini conversation
6. Server responds: init_success
7. ChatWindow: Display "Ready!"
```

### Query Flow (Read-only)

```
1. User: "Find walls between E2 and E3"
2. ChatWindow -> WebSocket -> Python MCP
3. Python -> Gemini API (with function tools)
4. Gemini response: function_call(findElementsBetweenGrids)
5. Python -> WebSocket: function_call message
6. ChatWindow: Execute RevitContextProvider.FindElementsBetweenGrids()
7. ChatWindow -> WebSocket: function_response
8. Python -> Gemini: Send function result
9. Gemini -> Python: Text response
10. Python -> WebSocket: ai_response
11. ChatWindow: Display AI message
```

### Command Flow (Write operation)

```
1. User: "Create a wall from grid A to B"
2. ChatWindow -> WebSocket -> Python MCP
3. Python -> Gemini API
4. Gemini response: function_call(createWall)
5. Python -> WebSocket: function_call message
6. ChatWindow: Detect command function
7. ChatWindow -> CommandHandler.ExecuteCommand()
8. CommandHandler: Raise ExternalEvent
9. Revit main thread: Execute() called
10. CommandExecutor.CreateWall() in transaction
11. Transaction commits
12. CommandHandler: Signal completion
13. ExecuteCommand returns result
14. ChatWindow -> WebSocket: function_response
15. Python -> Gemini: Send result
16. Gemini -> Python: Text response
17. Python -> WebSocket: ai_response
18. ChatWindow: Display confirmation
```

---

## Functions Reference

### Query Functions (5)

| Function | Description | Parameters |
|----------|-------------|------------|
| `findElementsBetweenGrids` | Find elements between two grids | startGrid, endGrid, category?, level? |
| `findElementsByCategory` | Find elements by category | category, level? |
| `findElementsByLevel` | Find elements on a level | level |
| `getElementDetails` | Get element properties | elementId |
| `listAllGrids` | List all grids in project | - |

### Command Functions (4)

| Function | Description | Parameters |
|----------|-------------|------------|
| `createWall` | Create wall between grids | startGrid, endGrid, level, height (mm) |
| `modifyElementParameter` | Change element parameter | elementId, parameterName, value |
| `deleteElement` | Delete element | elementId |
| `moveElement` | Move element in 3D space | elementId, x, y, z (mm) |

---

## Quick Start

### Prerequisites

- Python 3.9+
- .NET 8 SDK
- Autodesk Revit 2026

### Step 1: Start MCP Server

```bash
cd c:\RevitAss\mcp-server
start_server.bat
```

Expected: `MCP WebSocket Server started on ws://localhost:8765`

### Step 2: Build Plugin (Revit must be closed!)

```bash
cd c:\RevitAss
dotnet build RevitGeminiChat_NET8.csproj --configuration Debug
```

Expected: `Build succeeded. 0 Error(s)`

### Step 3: Launch Revit

1. Open Revit 2026
2. Open project with grids
3. Add-Ins -> Revit Gemini Chat
4. Chat window opens with connection status

---

## Testing Guide

### Test 1: Basic Connection

**Input**: Open chat window
**Expected**: Connection successful, ready message

### Test 2: List Grids

**Input**: "List all grids"
**Expected**: Grid names displayed (E2, E3, A, B, etc.)

### Test 3: Find Elements

**Input**: "Find walls between E2 and E3 on Level 1"
**Expected**: Element list with IDs

### Test 4: Create Wall

**Input**: "Create wall from grid A to B on Level 1, height 3000mm"
**Expected**: Wall created in Revit

### Test 5: Modify Parameter

**Input**: "Change Comments of element 12345 to 'AI Test'"
**Expected**: Parameter updated

---

## Roadmap

### Phase 1: Production Readiness

- [ ] Error logging to file
- [ ] User authentication
- [ ] API key rotation
- [ ] Rate limiting
- [ ] Usage analytics

### Phase 2: Cloud Deployment

- [ ] Deploy Python server to AWS/Azure
- [ ] WebSocket over WSS (TLS)
- [ ] Load balancing
- [ ] Database for conversation history
- [ ] Monitoring dashboard

### Phase 3: Autodesk App Store

- [ ] Forge/APS OAuth integration
- [ ] Subscription management ($49/month)
- [ ] Autodesk Store compliance
- [ ] Multi-Revit version support (2024, 2025)
- [ ] Multi-language support

### Phase 4: Advanced Features

- [ ] Image analysis (screenshots)
- [ ] 3D model suggestions
- [ ] BIM best practices checker
- [ ] Collaboration features
- [ ] Export to Excel/PDF reports

---

## Business Model

**Target**: Autodesk App Store at $49/month

| Item | Amount |
|------|--------|
| Subscription | $49/month |
| Autodesk Fee (25%) | -$12.25 |
| API + Hosting | ~$10 |
| **Profit per user** | **~$26/month** |

Target: 100 users = $2,600/month profit

---

## Support

For issues, check:
1. README.md troubleshooting section
2. docs/GeminiGuide/ for API reference
3. GitHub Issues

---

**Built for Revit Engineers**
