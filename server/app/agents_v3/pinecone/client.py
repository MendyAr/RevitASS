"""
Pinecone client wrapper for tool embeddings
"""
import os
import logging
from typing import Optional, List, Dict, Any

from pinecone import Pinecone, ServerlessSpec

logger = logging.getLogger(__name__)

# Constants
INDEX_NAME = os.environ.get("PINECONE_INDEX_NAME", "structor-index")
EMBEDDING_DIMENSION = 3072  # Gemini max dimensionality
NAMESPACE = "tools"


class PineconeClient:
    """
    Wrapper for Pinecone operations on tool embeddings.
    """

    def __init__(self, api_key: Optional[str] = None):
        self.api_key = api_key or os.environ.get("PINECONE_API_KEY")
        if not self.api_key:
            raise ValueError("PINECONE_API_KEY environment variable not set")

        self._client = Pinecone(api_key=self.api_key)
        self._index = None

    @property
    def index(self):
        """Get or create the index connection."""
        if self._index is None:
            self._index = self._client.Index(INDEX_NAME)
        return self._index

    def create_index_if_not_exists(self) -> bool:
        """
        Create the Pinecone index if it doesn't exist.

        Returns:
            True if index was created, False if already exists
        """
        existing_indexes = [idx.name for idx in self._client.list_indexes()]

        if INDEX_NAME in existing_indexes:
            logger.info(f"Index '{INDEX_NAME}' already exists")
            return False

        logger.info(f"Creating index '{INDEX_NAME}' with dimension={EMBEDDING_DIMENSION}")
        self._client.create_index(
            name=INDEX_NAME,
            dimension=EMBEDDING_DIMENSION,
            metric="cosine",
            spec=ServerlessSpec(
                cloud="aws",
                region="us-east-1"
            )
        )
        logger.info(f"Index '{INDEX_NAME}' created successfully")
        return True

    def upsert_vectors(self, vectors: List[Dict[str, Any]]) -> int:
        """
        Upsert vectors to the index.

        Args:
            vectors: List of dicts with 'id', 'values', 'metadata'

        Returns:
            Number of vectors upserted
        """
        # Pinecone recommends batches of 100
        batch_size = 100
        total_upserted = 0

        for i in range(0, len(vectors), batch_size):
            batch = vectors[i:i + batch_size]
            self.index.upsert(vectors=batch, namespace=NAMESPACE)
            total_upserted += len(batch)
            logger.debug(f"Upserted batch {i // batch_size + 1}, total: {total_upserted}")

        logger.info(f"Upserted {total_upserted} vectors to namespace '{NAMESPACE}'")
        return total_upserted

    def query(
        self,
        vector: List[float],
        top_k: int = 30,
        include_metadata: bool = True
    ) -> List[Dict[str, Any]]:
        """
        Query the index for similar vectors.

        Args:
            vector: Query embedding (3072 dimensions)
            top_k: Number of results to return
            include_metadata: Whether to include metadata in results

        Returns:
            List of matches with id, score, and metadata
        """
        results = self.index.query(
            namespace=NAMESPACE,
            vector=vector,
            top_k=top_k,
            include_metadata=include_metadata
        )
        return results.get("matches", [])

    def delete_all(self) -> None:
        """Delete all vectors in the namespace."""
        self.index.delete(delete_all=True, namespace=NAMESPACE)
        logger.info(f"Deleted all vectors from namespace '{NAMESPACE}'")

    def get_stats(self) -> Dict[str, Any]:
        """Get index statistics."""
        return self.index.describe_index_stats()


# Global client instance
_pinecone_client: Optional[PineconeClient] = None


def get_pinecone_client() -> PineconeClient:
    """Get or create the global Pinecone client."""
    global _pinecone_client
    if _pinecone_client is None:
        _pinecone_client = PineconeClient()
    return _pinecone_client
