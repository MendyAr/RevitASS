"""
Setup script for Pinecone index and tool embeddings.

Run this once to create the index and upsert all tool embeddings:
    python -m server.app.agents_v3.pinecone.setup
"""
import asyncio
import json
import logging
import os
import sys

# Add project root to path
project_root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))))
sys.path.insert(0, project_root)

# Load .env from server directory BEFORE importing config
from dotenv import load_dotenv
server_env = os.path.join(project_root, "server", ".env")
load_dotenv(server_env)
print(f"Loaded env from: {server_env}")

from google import genai
from google.genai import types

from server.app.tools import ALL_TOOLS
from server.app.tools.registry import FunctionRegistry
from server.app.agents_v3.pinecone.client import PineconeClient, EMBEDDING_DIMENSION

logging.basicConfig(level=logging.INFO)
logger = logging.getLogger(__name__)


def build_tool_text(tool: dict) -> str:
    """
    Build rich text representation of a tool for embedding.

    Includes name, description, parameters, domain, and type
    for better semantic matching.
    """
    name = tool["name"]
    description = tool["description"]
    parameters = tool.get("parameters", {})

    # Get metadata from registry
    metadata = FunctionRegistry.get_metadata(name)
    domain = metadata.domain if metadata else "general"
    func_type = metadata.type.value if metadata else "unknown"
    destructive = metadata.destructive if metadata else False

    # Build parameter summary
    props = parameters.get("properties", {})
    required = parameters.get("required", [])
    param_lines = []
    for param_name, param_info in props.items():
        req_marker = "(required)" if param_name in required else "(optional)"
        param_desc = param_info.get("description", "")
        param_type = param_info.get("type", "any")
        param_lines.append(f"  - {param_name} {req_marker}: {param_type} - {param_desc}")

    params_text = "\n".join(param_lines) if param_lines else "  No parameters"

    return f"""Tool: {name}
Description: {description}
Domain: {domain}
Type: {func_type}
Destructive: {destructive}
Parameters:
{params_text}"""


async def generate_and_upsert_embeddings():
    """Generate embeddings for all tools and upsert to Pinecone."""
    # Initialize clients
    gemini = genai.Client()
    pinecone = PineconeClient()

    # Create index if needed
    pinecone.create_index_if_not_exists()

    logger.info(f"Processing {len(ALL_TOOLS)} tools...")

    vectors = []
    for i, tool in enumerate(ALL_TOOLS):
        name = tool["name"]
        text = build_tool_text(tool)

        logger.debug(f"Embedding tool {i + 1}/{len(ALL_TOOLS)}: {name}")

        # Generate embedding with Gemini (RETRIEVAL_DOCUMENT for documents)
        result = gemini.models.embed_content(
            model="gemini-embedding-001",
            contents=text,
            config=types.EmbedContentConfig(
                task_type="RETRIEVAL_DOCUMENT",
                output_dimensionality=EMBEDDING_DIMENSION
            )
        )

        # Get metadata from registry
        metadata = FunctionRegistry.get_metadata(name)

        vectors.append({
            "id": name,
            "values": result.embeddings[0].values,
            "metadata": {
                "name": name,
                "description": tool["description"],
                "domain": metadata.domain if metadata else "general",
                "type": metadata.type.value if metadata else "unknown",
                "destructive": metadata.destructive if metadata else False,
                "requires_dry_run": metadata.requires_dry_run if metadata else False
            }
        })

        # Log progress every 10 tools
        if (i + 1) % 10 == 0:
            logger.info(f"Processed {i + 1}/{len(ALL_TOOLS)} tools")

    # Upsert all vectors
    logger.info("Upserting vectors to Pinecone...")
    pinecone.upsert_vectors(vectors)

    # Verify
    stats = pinecone.get_stats()
    logger.info(f"Index stats: {json.dumps(stats, indent=2, default=str)}")

    return len(vectors)


async def main():
    """Main entry point."""
    logger.info("Starting Pinecone setup...")

    try:
        count = await generate_and_upsert_embeddings()
        logger.info(f"Successfully upserted {count} tool embeddings to Pinecone")
    except Exception as e:
        logger.error(f"Setup failed: {e}")
        raise


if __name__ == "__main__":
    asyncio.run(main())
