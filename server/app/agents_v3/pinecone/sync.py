"""
Sync tool embeddings with Pinecone.

Run this when tools are added, modified, or removed:
    python -m server.app.agents_v3.pinecone.sync
"""
import asyncio
import logging
import sys
import os

# Add project root to path
project_root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))))
sys.path.insert(0, project_root)

# Load .env from server directory BEFORE importing config
from dotenv import load_dotenv
server_env = os.path.join(project_root, "server", ".env")
load_dotenv(server_env)

from google import genai
from google.genai import types

from server.app.tools import ALL_TOOLS
from server.app.tools.registry import FunctionRegistry
from server.app.agents_v3.pinecone.client import PineconeClient, EMBEDDING_DIMENSION
from server.app.agents_v3.pinecone.setup import build_tool_text

logging.basicConfig(level=logging.INFO)
logger = logging.getLogger(__name__)


async def sync_single_tool(tool_name: str) -> bool:
    """
    Sync a single tool's embedding to Pinecone.

    Args:
        tool_name: Name of the tool to sync

    Returns:
        True if successful
    """
    # Find tool definition
    tool = next((t for t in ALL_TOOLS if t["name"] == tool_name), None)
    if not tool:
        logger.error(f"Tool '{tool_name}' not found in registry")
        return False

    gemini = genai.Client()
    pinecone = PineconeClient()

    text = build_tool_text(tool)
    metadata = FunctionRegistry.get_metadata(tool_name)

    result = gemini.models.embed_content(
        model="gemini-embedding-001",
        contents=text,
        config=types.EmbedContentConfig(
            task_type="RETRIEVAL_DOCUMENT",
            output_dimensionality=EMBEDDING_DIMENSION
        )
    )

    pinecone.upsert_vectors([{
        "id": tool_name,
        "values": result.embeddings[0].values,
        "metadata": {
            "name": tool_name,
            "description": tool["description"],
            "domain": metadata.domain if metadata else "general",
            "type": metadata.type.value if metadata else "unknown",
            "destructive": metadata.destructive if metadata else False,
            "requires_dry_run": metadata.requires_dry_run if metadata else False
        }
    }])

    logger.info(f"Synced tool '{tool_name}' to Pinecone")
    return True


async def sync_all_tools() -> int:
    """
    Re-sync all tools to Pinecone.

    This deletes all existing embeddings and re-uploads.

    Returns:
        Number of tools synced
    """
    from server.app.agents_v3.pinecone.setup import generate_and_upsert_embeddings

    pinecone = PineconeClient()

    # Delete all existing vectors
    logger.info("Deleting existing embeddings...")
    pinecone.delete_all()

    # Re-upload all
    logger.info("Uploading new embeddings...")
    count = await generate_and_upsert_embeddings()

    return count


async def check_sync_status() -> Dict[str, Any]:
    """
    Check if Pinecone index is in sync with tool registry.

    Returns:
        Dict with sync status and any missing/extra tools
    """
    pinecone = PineconeClient()

    # Get tools in Pinecone
    stats = pinecone.get_stats()
    pinecone_count = stats.get("namespaces", {}).get("tools", {}).get("vector_count", 0)

    # Get tools in registry
    registry_count = len(ALL_TOOLS)
    registry_names = {t["name"] for t in ALL_TOOLS}

    # Query all tool names from Pinecone (fetch all vectors)
    # Note: For 61 tools, we can fetch all at once
    # For larger sets, would need pagination

    return {
        "in_sync": pinecone_count == registry_count,
        "pinecone_count": pinecone_count,
        "registry_count": registry_count,
        "difference": abs(pinecone_count - registry_count)
    }


async def main():
    """Main entry point for sync operations."""
    import argparse

    parser = argparse.ArgumentParser(description="Sync tool embeddings with Pinecone")
    parser.add_argument("--tool", type=str, help="Sync a single tool by name")
    parser.add_argument("--all", action="store_true", help="Re-sync all tools")
    parser.add_argument("--status", action="store_true", help="Check sync status")

    args = parser.parse_args()

    if args.status:
        status = await check_sync_status()
        print(f"Sync Status: {'IN SYNC' if status['in_sync'] else 'OUT OF SYNC'}")
        print(f"  Pinecone: {status['pinecone_count']} tools")
        print(f"  Registry: {status['registry_count']} tools")
        if not status['in_sync']:
            print(f"  Difference: {status['difference']} tools")

    elif args.tool:
        success = await sync_single_tool(args.tool)
        if success:
            print(f"Tool '{args.tool}' synced successfully")
        else:
            print(f"Failed to sync tool '{args.tool}'")
            sys.exit(1)

    elif args.all:
        count = await sync_all_tools()
        print(f"Synced {count} tools to Pinecone")

    else:
        parser.print_help()


if __name__ == "__main__":
    from typing import Dict, Any
    asyncio.run(main())
