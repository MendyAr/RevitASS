"""
Firebase Data Connect HTTP Client

Executes GraphQL queries and mutations against Firebase Data Connect REST API.
Uses service account authentication for server-to-server calls.

API Reference:
https://firebase.google.com/docs/reference/data-connect/rest/v1beta/projects.locations.services/executeGraphql
"""
import logging
from typing import Any, Dict, Optional
from datetime import datetime, timezone

import httpx
from google.auth import default as google_auth_default
from google.auth.transport.requests import Request as GoogleAuthRequest
from google.oauth2 import service_account

from ..config import settings

logger = logging.getLogger(__name__)


class DataConnectError(Exception):
    """Error from Firebase Data Connect API."""

    def __init__(self, message: str, errors: Optional[list] = None):
        super().__init__(message)
        self.errors = errors or []


class DataConnectClient:
    """
    HTTP client for Firebase Data Connect GraphQL API.

    Uses Google service account credentials for authentication.
    All operations are async for FastAPI compatibility.

    Endpoint format:
    https://firebasedataconnect.googleapis.com/v1beta/projects/{project}/locations/{location}/services/{service}:executeGraphql
    """

    # Data Connect API base URL
    BASE_URL = "https://firebasedataconnect.googleapis.com/v1beta"

    # OAuth2 scopes required for Data Connect
    SCOPES = ["https://www.googleapis.com/auth/cloud-platform"]

    def __init__(
        self,
        project_id: str,
        location: str,
        service_id: str,
        service_account_path: Optional[str] = None
    ):
        """
        Initialize Data Connect client.

        Args:
            project_id: Firebase project ID (e.g., "structor-10d26")
            location: Data Connect location (e.g., "us-central1")
            service_id: Data Connect service ID (e.g., "structor")
            service_account_path: Path to service account JSON (optional, uses ADC if not provided)
        """
        self.project_id = project_id
        self.location = location
        self.service_id = service_id

        # Build resource name for API calls
        self._resource_name = f"projects/{project_id}/locations/{location}/services/{service_id}"

        # Load credentials
        if service_account_path:
            self._credentials = service_account.Credentials.from_service_account_file(
                service_account_path,
                scopes=self.SCOPES
            )
        else:
            # Use Application Default Credentials (ADC) - works on Cloud Run
            self._credentials, _ = google_auth_default(scopes=self.SCOPES)

        # HTTP client (created lazily)
        self._http_client: Optional[httpx.AsyncClient] = None

        logger.info(f"DataConnectClient initialized for {self._resource_name}")

    async def _get_client(self) -> httpx.AsyncClient:
        """Get or create HTTP client."""
        if self._http_client is None or self._http_client.is_closed:
            self._http_client = httpx.AsyncClient(timeout=30.0)
        return self._http_client

    async def _get_auth_token(self) -> str:
        """Get OAuth2 access token, refreshing if needed."""
        if not self._credentials.valid:
            # Refresh credentials
            self._credentials.refresh(GoogleAuthRequest())
        return self._credentials.token

    async def execute_graphql(
        self,
        query: str,
        variables: Optional[Dict[str, Any]] = None,
        operation_name: Optional[str] = None
    ) -> Dict[str, Any]:
        """
        Execute a GraphQL query or mutation.

        Args:
            query: GraphQL query/mutation string
            variables: Variables for the query
            operation_name: Name of operation (required if query has multiple operations)

        Returns:
            GraphQL response data (the 'data' field from response)

        Raises:
            DataConnectError: If the API returns errors
        """
        url = f"{self.BASE_URL}/{self._resource_name}:executeGraphql"

        # Build request body
        body = {"query": query}
        if variables:
            body["variables"] = variables
        if operation_name:
            body["operationName"] = operation_name

        # Get auth token
        token = await self._get_auth_token()

        # Make request
        client = await self._get_client()
        response = await client.post(
            url,
            json=body,
            headers={
                "Authorization": f"Bearer {token}",
                "Content-Type": "application/json"
            }
        )

        # Parse response
        if response.status_code != 200:
            error_text = response.text
            logger.error(f"Data Connect API error: {response.status_code} - {error_text}")
            raise DataConnectError(f"API error: {response.status_code}", [{"message": error_text}])

        result = response.json()

        # Check for GraphQL errors
        if "errors" in result and result["errors"]:
            error_messages = [e.get("message", str(e)) for e in result["errors"]]
            logger.error(f"GraphQL errors: {error_messages}")
            raise DataConnectError("; ".join(error_messages), result["errors"])

        return result.get("data", {})

    async def execute_query(
        self,
        query_name: str,
        variables: Optional[Dict[str, Any]] = None
    ) -> Dict[str, Any]:
        """
        Execute a predefined query from queries.gql.

        This is a convenience method that wraps execute_graphql.
        The query_name should match a query defined in dataconnect/structor/queries.gql.

        Args:
            query_name: Name of the query (e.g., "GetUser", "ListConversations")
            variables: Variables for the query

        Returns:
            Query result data
        """
        # For predefined queries, we need to fetch the query definition
        # For now, we use inline queries - in production, you'd cache these
        query = self._get_predefined_query(query_name)
        return await self.execute_graphql(query, variables)

    async def execute_mutation(
        self,
        mutation_name: str,
        variables: Optional[Dict[str, Any]] = None
    ) -> Dict[str, Any]:
        """
        Execute a predefined mutation from mutations.gql.

        Args:
            mutation_name: Name of the mutation (e.g., "CreateConversation", "CreateMessage")
            variables: Variables for the mutation

        Returns:
            Mutation result data
        """
        mutation = self._get_predefined_mutation(mutation_name)
        return await self.execute_graphql(mutation, variables)

    def _get_predefined_query(self, name: str) -> str:
        """Get predefined query by name from embedded definitions."""
        queries = {
            "GetUser": """
                query GetUser($id: String!) {
                    user(id: $id) {
                        id
                        email
                        autodeskId
                        autodeskUsername
                        linkedAt
                        totalTokensUsed
                        createdAt
                    }
                }
            """,
            "ListConversations": """
                query ListConversations($userId: String!) {
                    conversations(where: { user: { id: { eq: $userId } } }, orderBy: { updatedAt: DESC }) {
                        id
                        title
                        adkSessionId
                        messageCount
                        createdAt
                        updatedAt
                    }
                }
            """,
            "GetConversation": """
                query GetConversation($id: UUID!) {
                    conversation(id: $id) {
                        id
                        title
                        adkSessionId
                        messageCount
                        totalPromptTokens
                        totalOutputTokens
                        totalCachedTokens
                        user { id }
                        createdAt
                        updatedAt
                    }
                }
            """,
            "GetMessages": """
                query GetMessages($conversationId: UUID!, $limit: Int) {
                    messages(
                        where: { conversation: { id: { eq: $conversationId } } }
                        orderBy: { createdAt: ASC }
                        limit: $limit
                    ) {
                        id
                        role
                        content
                        promptTokens
                        outputTokens
                        cachedTokens
                        totalTokens
                        taskId
                        createdAt
                    }
                }
            """,
            "GetTask": """
                query GetTask($id: UUID!) {
                    task(id: $id) {
                        id
                        userMessage
                        status
                        result
                        error
                        createdAt
                        completedAt
                        conversation { id }
                        user { id }
                    }
                }
            """,
            "ListUserTasks": """
                query ListUserTasks($userId: String!, $limit: Int) {
                    tasks(
                        where: { user: { id: { eq: $userId } } }
                        orderBy: { createdAt: DESC }
                        limit: $limit
                    ) {
                        id
                        userMessage
                        status
                        createdAt
                        completedAt
                        conversation { id, title }
                    }
                }
            """,
            "GetUserPreferences": """
                query GetUserPreferences($userId: String!) {
                    userPreferences(key: { userId: $userId }) {
                        language
                        responseStyle
                        updatedAt
                    }
                }
            """,
            "GetUserByAutodeskId": """
                query GetUserByAutodeskId($autodeskId: String!) {
                    users(where: { autodeskId: { eq: $autodeskId } }, limit: 1) {
                        id
                        email
                        autodeskId
                        autodeskUsername
                    }
                }
            """,
            "GetConversationBySession": """
                query GetConversationBySession($adkSessionId: String!, $userId: String!) {
                    conversations(
                        where: {
                            adkSessionId: { eq: $adkSessionId }
                            user: { id: { eq: $userId } }
                        }
                        limit: 1
                    ) {
                        id
                        title
                        adkSessionId
                        messageCount
                        createdAt
                        updatedAt
                    }
                }
            """,
            "GetRecentTask": """
                query GetRecentTask($conversationId: UUID!, $userId: String!) {
                    tasks(
                        where: {
                            conversation: { id: { eq: $conversationId } }
                            user: { id: { eq: $userId } }
                        }
                        orderBy: { createdAt: DESC }
                        limit: 1
                    ) {
                        id
                        userMessage
                        status
                        createdAt
                        conversation { id }
                        user { id }
                    }
                }
            """,
            "GetRecentMessage": """
                query GetRecentMessage($conversationId: UUID!) {
                    messages(
                        where: { conversation: { id: { eq: $conversationId } } }
                        orderBy: { createdAt: DESC }
                        limit: 1
                    ) {
                        id
                        role
                        content
                        promptTokens
                        outputTokens
                        cachedTokens
                        totalTokens
                        taskId
                        createdAt
                    }
                }
            """,
        }

        if name not in queries:
            raise ValueError(f"Unknown query: {name}. Available: {list(queries.keys())}")
        return queries[name]

    def _get_predefined_mutation(self, name: str) -> str:
        """Get predefined mutation by name from embedded definitions."""
        mutations = {
            "UpsertUser": """
                mutation UpsertUser($id: String!, $email: String) {
                    user_upsert(data: { id: $id, email: $email })
                }
            """,
            "CreateConversation": """
                mutation CreateConversation($userId: String!, $title: String, $adkSessionId: String) {
                    conversation_insert(data: {
                        user: { id: $userId }
                        title: $title
                        adkSessionId: $adkSessionId
                    })
                }
            """,
            "UpdateConversation": """
                mutation UpdateConversation($id: UUID!, $title: String, $messageCount: Int, $adkSessionId: String, $updatedAt: Timestamp) {
                    conversation_update(id: $id, data: {
                        title: $title
                        messageCount: $messageCount
                        adkSessionId: $adkSessionId
                        updatedAt: $updatedAt
                    })
                }
            """,
            "DeleteConversation": """
                mutation DeleteConversation($id: UUID!) {
                    conversation_delete(id: $id)
                }
            """,
            "CreateMessage": """
                mutation CreateMessage($conversationId: UUID!, $role: MessageRole!, $content: String!, $promptTokens: Int, $outputTokens: Int, $cachedTokens: Int, $totalTokens: Int, $taskId: String) {
                    message_insert(data: {
                        conversation: { id: $conversationId }
                        role: $role
                        content: $content
                        promptTokens: $promptTokens
                        outputTokens: $outputTokens
                        cachedTokens: $cachedTokens
                        totalTokens: $totalTokens
                        taskId: $taskId
                    })
                }
            """,
            "CreateTask": """
                mutation CreateTask($conversationId: UUID!, $userId: String!, $userMessage: String!) {
                    task_insert(data: {
                        conversation: { id: $conversationId }
                        user: { id: $userId }
                        userMessage: $userMessage
                    })
                }
            """,
            "UpdateTask": """
                mutation UpdateTask($id: UUID!, $status: TaskStatus, $result: String, $error: String, $completedAt: Timestamp) {
                    task_update(id: $id, data: {
                        status: $status
                        result: $result
                        error: $error
                        completedAt: $completedAt
                    })
                }
            """,
            "UpsertPreferences": """
                mutation UpsertPreferences($userId: String!, $language: String, $responseStyle: String) {
                    userPreferences_upsert(data: {
                        user: { id: $userId }
                        language: $language
                        responseStyle: $responseStyle
                    })
                }
            """,
            "IncrementMessageCount": """
                mutation IncrementMessageCount($id: UUID!, $newCount: Int!) {
                    conversation_update(id: $id, data: {
                        messageCount: $newCount
                    })
                }
            """,
            "LinkAutodeskAccount": """
                mutation LinkAutodeskAccount($userId: String!, $autodeskId: String!, $autodeskUsername: String) {
                    user_update(id: $userId, data: {
                        autodeskId: $autodeskId
                        autodeskUsername: $autodeskUsername
                    })
                }
            """,
            "UpdateConversationTokens": """
                mutation UpdateConversationTokens($id: UUID!, $totalPromptTokens: Int!, $totalOutputTokens: Int!, $totalCachedTokens: Int!) {
                    conversation_update(id: $id, data: {
                        totalPromptTokens: $totalPromptTokens
                        totalOutputTokens: $totalOutputTokens
                        totalCachedTokens: $totalCachedTokens
                    })
                }
            """,
            "UpdateUserTokens": """
                mutation UpdateUserTokens($userId: String!, $totalTokensUsed: Int!) {
                    user_update(id: $userId, data: {
                        totalTokensUsed: $totalTokensUsed
                    })
                }
            """,
        }

        if name not in mutations:
            raise ValueError(f"Unknown mutation: {name}. Available: {list(mutations.keys())}")
        return mutations[name]

    async def close(self):
        """Close the HTTP client."""
        if self._http_client and not self._http_client.is_closed:
            await self._http_client.aclose()
            self._http_client = None


# Global client instance (created on first use)
_client: Optional[DataConnectClient] = None


def get_dataconnect_client() -> DataConnectClient:
    """
    Get or create the global Data Connect client.

    Uses settings from config.py:
    - FIREBASE_PROJECT_ID
    - DATA_CONNECT_LOCATION (defaults to us-central1)
    - DATA_CONNECT_SERVICE_ID (defaults to structor)
    - FIREBASE_SERVICE_ACCOUNT_PATH (optional)
    """
    global _client

    if _client is None:
        _client = DataConnectClient(
            project_id=settings.FIREBASE_PROJECT_ID,
            location=getattr(settings, "DATA_CONNECT_LOCATION", "us-central1"),
            service_id=getattr(settings, "DATA_CONNECT_SERVICE_ID", "structor"),
            service_account_path=settings.FIREBASE_SERVICE_ACCOUNT_PATH or None
        )

    return _client


async def close_dataconnect_client():
    """Close the global Data Connect client."""
    global _client
    if _client:
        await _client.close()
        _client = None
