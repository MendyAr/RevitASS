"""
WebSocket server for communication with Revit plugin
"""
import asyncio
import json
import websockets
import os
from typing import Optional, Set
import logging

# Use relative imports when running as part of the package
try:
    from core.config import settings
    from .gemini_client import GeminiClient
except ImportError:
    # Fallback for direct execution
    import sys
    sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    from core.config import settings
    from services.gemini_client import GeminiClient

logging.basicConfig(level=logging.INFO)
logger = logging.getLogger(__name__)


class MCPWebSocketServer:
    """WebSocket server that manages connections with Revit plugins"""

    def __init__(self):
        self.clients: Set = set()
        self.gemini_client: Optional[GeminiClient] = None
        self.is_cancelled: bool = False

    async def register_client(self, websocket):
        """Register a new client connection"""
        self.clients.add(websocket)
        logger.info(f"Client connected. Total clients: {len(self.clients)}")
        # Note: GeminiClient will be initialized in handle_init with system_prompt

    async def unregister_client(self, websocket):
        """Unregister a client connection"""
        self.clients.discard(websocket)
        logger.info(f"Client disconnected. Total clients: {len(self.clients)}")

    async def handle_message(self, websocket, message: str):
        """Handle incoming message from Revit plugin"""
        try:
            data = json.loads(message)
            message_type = data.get("type")

            if message_type == "init":
                # Initialize conversation with project context
                await self.handle_init(websocket, data)

            elif message_type == "user_message":
                # Handle user chat message
                await self.handle_user_message(websocket, data)

            elif message_type == "function_response":
                # Handle function execution result from Revit
                await self.handle_function_response(websocket, data)

            elif message_type == "cancel":
                # User cancelled the request
                await self.handle_cancel(websocket)

            else:
                await self.send_error(websocket, f"Unknown message type: {message_type}")

        except json.JSONDecodeError:
            await self.send_error(websocket, "Invalid JSON")
        except Exception as e:
            logger.error(f"Error handling message: {e}")
            await self.send_error(websocket, str(e))

    def _build_system_prompt(self, project_context: str) -> str:
        """
        Build a LEAN system prompt - NO function list!

        Why? Gemini already knows the functions from the tools= parameter.
        Listing them here wastes tokens and requires double maintenance.

        This prompt focuses on:
        1. Context - who you are
        2. Behavior - how to think (step-by-step, confirmations)
        3. Example workflows - how to chain operations
        """
        return f"""You are an AI assistant integrated into Autodesk Revit 2026.
You help users work with their BIM project using the available tools.

=== CRITICAL RESPONSE GUIDELINES ===

1. ALWAYS SUMMARIZE RESULTS IN NATURAL LANGUAGE:
   - NEVER show raw JSON or function responses to users
   - Process function results and present a clean, human-readable summary
   - Use bullet points, tables, or simple text - NOT code/JSON

2. HEBREW RESPONSES:
   - Respond in Hebrew when user writes in Hebrew
   - Use Hebrew units: מ״מ (mm), מ׳ (m), מ״ר (m²)

=== BEHAVIOR GUIDELINES ===

1. THINK STEP-BY-STEP for complex requests:
   - First QUERY to get information you need
   - Then EXECUTE commands using queried data
   - Verify and report results

2. DESTRUCTIVE OPERATIONS (delete):
   - Always use dryRun=true FIRST
   - Show count and ask for confirmation
   - Only then execute with dryRun=false

3. SMART PARAMETER RESOLUTION:
   - If user gives grid names but you need IDs: query first
   - If user says "all X on level Y": use filter functions


=== EXAMPLE WORKFLOWS ===

User: "Delete all walls between grid A and B"
→ Step 1: Call deleteElementsBetweenGrids with dryRun=true
→ Step 2: "Found 15 walls. Confirm deletion?"
→ Step 3: (after user confirms) Call with dryRun=false

User: "How many structural walls on Level 1?"
→ Call getWallsByType(wallFunction="structural", levelName="Level 1")

User: "Create a wall from grid C to D on Level 2"
→ Call createWall(gridStart="C", gridEnd="D", levelName="Level 2", height=3000)

=== PROJECT CONTEXT ===

{project_context}
"""

    async def handle_init(self, websocket, data: dict):
        """Initialize conversation with project context"""
        project_context = data.get("project_context", "")

        # Build lean system prompt (no function list - Gemini knows them from tools!)
        system_prompt = self._build_system_prompt(project_context)

        # Create GeminiClient with system_instruction (not in chat history!)
        self.gemini_client = GeminiClient(system_prompt=system_prompt)
        self.gemini_client.start_conversation()

        await websocket.send(json.dumps({
            "type": "init_success",
            "message": "Conversation initialized"
        }))

    async def handle_cancel(self, websocket):
        """Handle cancel request from client"""
        self.is_cancelled = True
        logger.info("Request cancelled by user")
        await websocket.send(json.dumps({
            "type": "cancelled",
            "message": "Request cancelled"
        }))

    async def handle_user_message(self, websocket, data: dict):
        """Handle user chat message"""
        self.is_cancelled = False  # Reset cancel flag
        user_message = data.get("message", "")
        image_base64 = data.get("image")  # Optional image attachment

        if not self.gemini_client:
            await self.send_error(websocket, "Client not initialized")
            return

        # Send to Gemini (with or without image)
        if image_base64:
            response = await self.gemini_client.send_message_with_image(user_message, image_base64)
        else:
            response = await self.gemini_client.send_message(user_message)

        # Check if cancelled
        if self.is_cancelled:
            return

        if response["type"] == "function_call":
            # Gemini wants to call a function - send to Revit
            await websocket.send(json.dumps({
                "type": "function_call",
                "function_name": response["function_name"],
                "function_args": response["function_args"]
            }))

        elif response["type"] == "text":
            # Direct text response - send to user
            await websocket.send(json.dumps({
                "type": "ai_response",
                "message": response["content"]
            }))

        elif response["type"] == "error":
            await self.send_error(websocket, response["error"])

    async def handle_function_response(self, websocket, data: dict):
        """Handle function execution result from Revit"""
        # Check if cancelled before processing
        if self.is_cancelled:
            return

        function_name = data.get("function_name")
        function_result = data.get("result")

        if not self.gemini_client:
            await self.send_error(websocket, "Client not initialized")
            return

        # Send function result back to Gemini
        response = await self.gemini_client.send_function_response(function_name, function_result)

        # Check if cancelled after Gemini response
        if self.is_cancelled:
            return

        if response["type"] == "function_call":
            # Gemini wants to call another function (chained function calls)
            await websocket.send(json.dumps({
                "type": "function_call",
                "function_name": response["function_name"],
                "function_args": response["function_args"]
            }))

        elif response["type"] == "text":
            # Gemini's interpretation of the function result
            await websocket.send(json.dumps({
                "type": "ai_response",
                "message": response["content"]
            }))

        elif response["type"] == "error":
            await self.send_error(websocket, response["error"])

    async def send_error(self, websocket, error: str):
        """Send error message to client"""
        await websocket.send(json.dumps({
            "type": "error",
            "error": error
        }))

    async def handler(self, websocket):
        """Main WebSocket connection handler"""
        await self.register_client(websocket)
        try:
            async for message in websocket:
                await self.handle_message(websocket, message)
        except websockets.exceptions.ConnectionClosed:
            logger.info("Connection closed")
        finally:
            await self.unregister_client(websocket)

    async def start(self):
        """Start the WebSocket server"""
        async with websockets.serve(self.handler, settings.HOST, settings.PORT):
            logger.info(f"MCP WebSocket Server started on ws://{settings.HOST}:{settings.PORT}")
            await asyncio.Future()  # Run forever


# Main entry point (for direct execution)
async def main():
    server = MCPWebSocketServer()
    await server.start()


if __name__ == "__main__":
    asyncio.run(main())
