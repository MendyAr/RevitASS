"""
MCP Server - Main Entry Point

Revit Gemini Chat MCP Server
Handles WebSocket communication between Revit plugin and Gemini AI.
"""
import asyncio
import logging
import sys
import os

# Ensure the package root is in the path
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from services.websocket_server import MCPWebSocketServer
from core.config import settings

# Configure logging
logging.basicConfig(
    level=getattr(logging, settings.LOG_LEVEL),
    format='%(asctime)s - %(name)s - %(levelname)s - %(message)s'
)
logger = logging.getLogger(__name__)


async def main():
    """Main entry point for the MCP server"""
    logger.info("=" * 60)
    logger.info("Revit Gemini Chat MCP Server")
    logger.info("=" * 60)
    logger.info(f"Model: {settings.GEMINI_MODEL}")
    logger.info(f"Server: ws://{settings.HOST}:{settings.PORT}")
    logger.info("=" * 60)

    server = MCPWebSocketServer()
    await server.start()


if __name__ == "__main__":
    try:
        asyncio.run(main())
    except KeyboardInterrupt:
        logger.info("Server shutdown requested")
    except Exception as e:
        logger.error(f"Server error: {e}")
        sys.exit(1)
