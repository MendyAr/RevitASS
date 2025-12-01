# Deployment Instructions for Revit AI Assistant

## For Your Friend (Who Has Revit 2026)

### Prerequisites
- Autodesk Revit 2026 installed
- Python 3.9+ installed
- .NET 8 SDK installed

### Installation Steps

#### Step 1: Get the Source Code
Copy the entire `RevitAss` folder to your machine (e.g., `C:\RevitAss`)

#### Step 2: Build the Revit Add-in

1. **Close Revit completely** (important!)

2. Open PowerShell or Command Prompt in the `C:\RevitAss` folder

3. Build the project:
   ```bash
   dotnet build RevitGeminiChat_NET8.csproj --configuration Release
   ```

4. After successful build, you'll have the DLL at:
   ```
   C:\RevitAss\bin\Release\RevitGeminiChat_NET8.dll
   ```

#### Step 3: Install the Revit Add-in

1. Edit the `RevitGeminiChat.addin` file and update the Assembly path to match your build output:
   ```xml
   <Assembly>C:\RevitAss\bin\Release\RevitGeminiChat_NET8.dll</Assembly>
   ```

2. Copy `RevitGeminiChat.addin` to:
   ```
   C:\ProgramData\Autodesk\Revit\Addins\2026\
   ```

#### Step 4: Setup Python WebSocket Server

1. Navigate to the mcp-server folder:
   ```bash
   cd C:\RevitAss\mcp-server
   ```

2. Install Python dependencies:
   ```bash
   pip install -r requirements.txt
   ```

3. Start the WebSocket server:
   ```bash
   python websocket_server.py
   ```

   You should see:
   ```
   INFO:__main__:MCP WebSocket Server started on ws://localhost:8765
   ```

#### Step 5: Launch Revit

1. Open Autodesk Revit 2026
2. Open a project (or create a new one with some grids)
3. Go to **Add-Ins** tab → **BuildEd - AI Assistant** button
4. The chat window will open and connect to the MCP server

### Running the Add-in

**Every time you want to use the add-in:**

1. Start the Python server first:
   ```bash
   cd C:\RevitAss\mcp-server
   python websocket_server.py
   ```

2. Launch Revit and click the **BuildEd - AI Assistant** button

### Troubleshooting

**"Failed to connect to MCP server"**
- Make sure Python server is running on `localhost:8765`
- Check Windows Firewall isn't blocking port 8765

**"The file is locked by Autodesk Revit"**
- Close Revit completely before rebuilding

**Build errors about RevitAPI**
- Make sure Revit 2026 is installed
- Check the paths in `RevitGeminiChat_NET8.csproj` point to your Revit installation

---

## Alternative: Using the Server Remotely

If you want to run the Python WebSocket server on a different machine (e.g., the developer's machine), you need to:

1. **On the server machine:**
   - Edit `mcp-server/config.py` and change:
     ```python
     HOST: str = "0.0.0.0"  # Listen on all interfaces
     ```
   - Make sure port 8765 is open in the firewall
   - Start the server

2. **On your machine (with Revit):**
   - Edit `src\UI\ChatWindow.xaml.cs` line 42:
     ```csharp
     _wsClient = new WebSocketClient("ws://SERVER_IP_ADDRESS:8765");
     ```
     Replace `SERVER_IP_ADDRESS` with the actual IP (e.g., `ws://192.168.1.100:8765`)

   - Rebuild the project and reinstall

This way, the server runs remotely and you only need the Revit add-in locally.
