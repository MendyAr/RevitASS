"""
Task API Endpoints - V3 Single LLM with Pinecone Tool Selection.

Architecture:
1. Embed query with Gemini (QUESTION_ANSWERING, 3072-dim)
2. Search Pinecone for top 30 relevant tools
3. Single Gemini LLM with function calling
4. Tool proxy to Revit client
5. Save to Data Connect

Result: 1 LLM call + Pinecone vector search.

Persistence: Firebase Data Connect (GraphQL) stores all conversations and messages.
"""
import logging
from typing import Optional, Dict, Any, List
from fastapi import APIRouter, Depends, HTTPException, BackgroundTasks
import asyncio
import time

from google.genai import types as genai_types

from ....models.requests import CreateTaskRequest, SubmitToolResultRequest, WorkflowConfirmRequest
from ....models.responses import (
    TaskResponse, TaskCreatedResponse, PendingToolCallsResponse,
    ToolCallInfo, WorkflowConfirmResponse, WorkflowEventInfo
)
from ....core.firebase_security import verify_firebase_token
from ....db import (
    get_dataconnect_repository,
    TaskStatus, MessageRole
)
from ....config import settings
from ....agents_v3 import StructorLLM, get_structor_llm
from ....agents.tools import get_tool_proxy_manager
from ....dependencies import get_session_manager

logger = logging.getLogger(__name__)


def get_repository(user_id: str):
    """Get Data Connect repository."""
    return get_dataconnect_repository(user_id)

router = APIRouter(prefix="/tasks", tags=["tasks"])

# In-memory tracking for task metrics
_task_metrics: Dict[str, Dict[str, Any]] = {}


def get_user_id(claims: dict = Depends(verify_firebase_token)) -> str:
    """Dependency to get user_id from Firebase token."""
    return claims["uid"]


async def get_conversation_id_from_session(session_id: str, user_id: str) -> str:
    """
    Get the real conversation_id from SessionManager or Data Connect.

    The client sends session_id (SessionManager UUID), but we need
    conversation_id (Data Connect document ID) for database operations.

    After server restarts (Cloud Run deployments), in-memory SessionManager
    loses mappings. We recover by querying Data Connect for existing conversations.

    Args:
        session_id: The session ID from the client request
        user_id: The Firebase user ID for creating fallback conversation

    Returns:
        The conversation_id (Data Connect document ID) for database operations
    """
    session_manager = get_session_manager()
    session = session_manager.get_session(session_id)

    if session and session.conversation_id:
        logger.debug(
            f"Session lookup: session_id={session_id} → conversation_id={session.conversation_id}"
        )
        return session.conversation_id

    # Session not found in memory (server restart, session expired, etc.)
    # Try to find the most recent conversation for this user in Data Connect
    repo = get_repository(user_id)

    try:
        existing_conversations = await repo.get_conversations(limit=1)
        if existing_conversations:
            # Use the most recent conversation to preserve context
            existing_id = str(existing_conversations[0].id)
            logger.info(
                f"Session {session_id} not in memory, recovered conversation {existing_id} from Data Connect"
            )

            # Cache the mapping in SessionManager for future requests
            new_session = session_manager.create_session(
                project_context=None,
                language="he",
                device_id=user_id,
                conversation_id=existing_id
            )
            # Update the session_id in memory to match what client expects
            # (This is a workaround - ideally client would send conversation_id)

            return existing_id
    except Exception as e:
        logger.warning(f"Failed to query existing conversations: {e}")

    # No existing conversation found - create a new one
    logger.info(f"No existing conversation for user {user_id}, creating new one")
    conversation = await repo.create_conversation(title="Chat")
    new_conversation_id = str(conversation.id)

    return new_conversation_id


# Maximum timeout for entire background task (90 seconds for complex operations)
BACKGROUND_TASK_TIMEOUT_SECONDS = 90.0


async def _load_conversation_history(repo, conversation_id: str) -> List[genai_types.Content]:
    """
    Load conversation history from Data Connect and convert to Gemini format.

    Gemini Chat API is stateless - full history must be sent each request.
    Google's implicit caching automatically optimizes repeated prefixes.

    Preserves function call metadata when available for proper multi-turn context.

    Args:
        repo: DataConnectRepository instance
        conversation_id: The conversation to load history from

    Returns:
        List of Gemini Content objects representing the conversation history
    """
    try:
        # Load last 50 messages (enough for context, not too expensive)
        messages = await repo.get_messages(conversation_id, limit=50)
        if not messages:
            return []

        history = []
        for msg in messages:
            # Map MessageRole to Gemini role ("user" or "model")
            role = "user" if msg.role == MessageRole.USER else "model"

            parts = []

            # Check for function call metadata (stored in message metadata)
            metadata = getattr(msg, 'metadata', None)
            if metadata:
                # Reconstruct function call parts if present
                function_calls = metadata.get('function_calls', [])
                for fc in function_calls:
                    if fc.get('name'):
                        parts.append(genai_types.Part.from_function_call(
                            name=fc['name'],
                            args=fc.get('args', {})
                        ))

                # Reconstruct function response parts if present
                function_responses = metadata.get('function_responses', [])
                for fr in function_responses:
                    if fr.get('name'):
                        parts.append(genai_types.Part.from_function_response(
                            name=fr['name'],
                            response=fr.get('response', {})
                        ))

            # Add text content (always include if present)
            if msg.content:
                parts.append(genai_types.Part(text=msg.content))

            # Only add to history if we have parts
            if parts:
                history.append(genai_types.Content(role=role, parts=parts))

        logger.info(f"Loaded {len(history)} messages for conversation {conversation_id}")
        return history
    except Exception as e:
        logger.warning(f"Failed to load conversation history for {conversation_id}: {e}")
        return []


async def _update_conversation_tokens(repo, conversation_id: str, token_usage: Dict[str, int]) -> None:
    """Update conversation token aggregates (adds to existing totals)."""
    try:
        prompt_tokens = token_usage.get("prompt_token_count") or 0
        output_tokens = token_usage.get("candidates_token_count") or 0
        cached_tokens = token_usage.get("cached_content_token_count") or 0

        if prompt_tokens or output_tokens or cached_tokens:
            await repo.update_conversation_tokens(
                conversation_id,
                prompt_tokens=prompt_tokens,
                output_tokens=output_tokens,
                cached_tokens=cached_tokens
            )
    except Exception as e:
        logger.warning(f"Failed to update conversation tokens: {e}")


async def _update_user_tokens(repo, user_id: str, tokens: int) -> None:
    """Update user's lifetime token usage."""
    try:
        if tokens > 0:
            await repo.update_user_tokens(user_id, tokens)
    except Exception as e:
        logger.warning(f"Failed to update user tokens: {e}")


async def run_task_in_background(
    task_id: str,
    conversation_id: str,
    user_id: str,
    user_message: str,
    project_context: Optional[str] = None,
):
    """Background task to run the v2 agent system with real-time DB sync."""
    from opentelemetry import context
    from ....core.request_context import RequestContext

    # Detach context
    token = context.attach(context.Context())

    # Set task_id and user_id in request context so tools can access them
    RequestContext.set_task_id(task_id)
    RequestContext.set_user_id(user_id)

    logger.info(f"Background task started for task {task_id}")

    try:
        repo = get_repository(user_id)

        try:
            # Wrap entire agent execution in a timeout
            await asyncio.wait_for(
                _run_v3_agent(task_id, conversation_id, user_id, user_message, project_context, repo),
                timeout=BACKGROUND_TASK_TIMEOUT_SECONDS
            )

        except asyncio.TimeoutError:
            logger.error(f"Task {task_id} timed out after {BACKGROUND_TASK_TIMEOUT_SECONDS}s")
            await repo.update_task_status(
                task_id,
                TaskStatus.FAILED,
                error=f"Task timed out after {BACKGROUND_TASK_TIMEOUT_SECONDS} seconds. The Revit client may not be connected or responding."
            )
            # Cancel any pending tool calls
            manager = get_tool_proxy_manager()
            await manager.cancel_task_calls(task_id)

        except Exception as e:
            logger.error(f"Task {task_id} failed: {e}", exc_info=True)
            await repo.update_task_status(task_id, TaskStatus.FAILED, error=str(e))
    finally:
        context.detach(token)


async def _run_v3_agent(
    task_id: str,
    conversation_id: str,
    user_id: str,
    user_message: str,
    project_context: Optional[str],
    repo,
):
    """Run the V3 single LLM with Pinecone tool selection."""
    import time
    start_time = time.time()

    llm = get_structor_llm()

    # Update task status
    await repo.update_task_status(task_id, TaskStatus.EXECUTING)

    # Load conversation history from Data Connect for context continuity
    history = await _load_conversation_history(repo, conversation_id)

    from ....agents_v3.prompts import SYSTEM_PROMPT
    final_system_prompt = SYSTEM_PROMPT
    if project_context:
        final_system_prompt = f"{SYSTEM_PROMPT}\n\n{project_context}"

    # Process with single LLM + Pinecone tool selection
    try:
        result = await llm.process(
            session_id=conversation_id,
            user_message=user_message,
            task_id=task_id,
            history=history,  # Pass loaded conversation history
            system_prompt=final_system_prompt,
            top_k_tools=30
        )

        # Check for errors
        if result.get("error"):
            logger.error(f"Task {task_id} error: {result['error']}")
            await repo.update_task_status(task_id, TaskStatus.FAILED, error=result["error"])
            return

        result_text = result.get("response", "Task completed.")
        function_calls = result.get("function_calls", [])
        tools_used = result.get("tools_used", [])
        domains = result.get("domains", [])
        token_usage = result.get("token_usage", {})

        # Calculate metrics
        duration_ms = (time.time() - start_time) * 1000
        metrics = {
            "mode": "v3_single_llm",
            "llm_calls": 1 + len(function_calls),  # Initial + function calling rounds
            "tools_filtered_count": len(tools_used),
            "tools_executed": len(function_calls),
            "domains": domains,
            "domain_count": len(domains),
            "duration_ms": duration_ms,
            "token_usage": token_usage
        }
        _task_metrics[task_id] = metrics

        # Save assistant message with token tracking
        try:
            await repo.create_message(
                conversation_id=conversation_id,
                role=MessageRole.ASSISTANT,
                content=result_text,
                task_id=task_id,
                prompt_tokens=token_usage.get("prompt_token_count") or 0,
                output_tokens=token_usage.get("candidates_token_count") or 0,
                cached_tokens=token_usage.get("cached_content_token_count") or 0,
                total_tokens=token_usage.get("total_token_count") or 0
            )
        except Exception as e:
            logger.warning(f"Failed to save assistant message: {e}")

        # Update conversation token aggregates
        await _update_conversation_tokens(repo, conversation_id, token_usage)

        # Update user lifetime token usage
        await _update_user_tokens(repo, user_id, token_usage.get("total_token_count") or 0)

        await repo.update_task_status(task_id, TaskStatus.COMPLETED, result_text=result_text)

        logger.info(
            f"Task {task_id} completed: domains={domains}, tools={len(tools_used)}, "
            f"executed={len(function_calls)}, duration={duration_ms:.0f}ms, "
            f"tokens={{prompt: {token_usage.get('prompt_token_count') or 0}, "
            f"output: {token_usage.get('candidates_token_count') or 0}, "
            f"cached: {token_usage.get('cached_content_token_count') or 0}}}"
        )

    except Exception as e:
        logger.error(f"Task {task_id} failed: {e}", exc_info=True)
        await repo.update_task_status(task_id, TaskStatus.FAILED, error=str(e))


@router.post("", response_model=TaskCreatedResponse)
async def create_task(
    request: CreateTaskRequest,
    background_tasks: BackgroundTasks,
    user_id: str = Depends(get_user_id),
):
    """
    Create a new task with V2 3-stage pipeline.

    Flow:
    1. Classifier (1 LLM) determines mode:
       - mode=answer → direct response (1 LLM call)
       - mode=action → ToolSelector + Executor (2 LLM calls)
    2. Background task handles execution

    Note: session_id maps to conversation_id for database operations.
    """
    repo = get_repository(user_id)

    # Get the real conversation_id from SessionManager
    # (session_id and conversation_id are different UUIDs!)
    conversation_id = await get_conversation_id_from_session(request.session_id, user_id)
    logger.info(f"V2 routing: session_id={request.session_id} → conversation_id={conversation_id}")

    # Create task
    task = await repo.create_task(conversation_id, request.message)
    task_id = str(task.id)

    # Save user message to messages table
    try:
        await repo.create_message(
            conversation_id=conversation_id,
            role=MessageRole.USER,
            content=request.message,
            task_id=task_id
        )
    except Exception as e:
        logger.warning(f"Failed to save user message: {e}")

    # Run V2 agent system in background
    background_tasks.add_task(
        run_task_in_background,
        task_id,
        conversation_id,
        user_id,
        request.message,
        request.project_context,
    )

    return TaskCreatedResponse(task_id=str(task.id), status=task.status.value)


@router.get("/{task_id}", response_model=TaskResponse)
async def get_task(
    task_id: str,
    wait: float = 0,
    user_id: str = Depends(get_user_id),
):
    """Get task status with optional long-polling."""
    repo = get_repository(user_id)
    manager = get_tool_proxy_manager()

    # Long-poll: block until completion, tool needed, or timeout.
    if wait and wait > 0:
        deadline = time.monotonic() + min(wait, 30.0)
        poll_interval = 0.25
        while True:
            task = await repo.get_task(task_id)
            if not task:
                raise HTTPException(status_code=404, detail="Task not found")

            if task.status in (TaskStatus.COMPLETED, TaskStatus.FAILED, TaskStatus.CANCELLED):
                break

            has_pending_tool_calls = await manager.has_pending_calls(task_id)
            if has_pending_tool_calls:
                break

            if time.monotonic() >= deadline:
                break

            await asyncio.sleep(poll_interval)

    task = await repo.get_task(task_id)
    if not task:
        raise HTTPException(status_code=404, detail="Task not found")

    has_pending_tool_calls = await manager.has_pending_calls(task_id)

    # Get metrics if available
    metrics = _task_metrics.get(task_id, {})
    execution_mode = metrics.get("mode")

    return TaskResponse(
        id=str(task.id),
        session_id=str(task.conversation_id),  # Map conversation_id to session_id for compatibility
        user_message=task.user_message,
        status=task.status.value,
        has_pending_tool_calls=has_pending_tool_calls,
        plan_summary=None,  # Not used in v2
        result=task.result,
        error=task.error,
        created_at=task.created_at,
        updated_at=task.created_at,  # Use created_at as fallback
        completed_at=task.completed_at,
        steps=[],  # Not used in v2
        awaiting_confirmation=False,  # Not used in v2 (safety layer handles differently)
        confirmation_message=None,
        pending_step=None,
        execution_path=execution_mode,  # Use mode as execution path indicator
        workflow_id=None,  # Not used in v2
    )


@router.get("/{task_id}/pending-calls", response_model=PendingToolCallsResponse)
async def get_pending_calls(
    task_id: str,
    user_id: str = Depends(get_user_id),
):
    """Get pending tool calls for a task."""
    manager = get_tool_proxy_manager()
    pending = await manager.get_pending_calls(task_id)
    
    calls = [
        ToolCallInfo(
            id=call["id"],
            function_name=call["function_name"],
            arguments=call["arguments"],
            status="executing",
        )
        for call in pending
    ]
    
    return PendingToolCallsResponse(
        task_id=task_id,
        pending_calls=calls,
        has_pending=len(calls) > 0,
    )


@router.post("/{task_id}/tool-result")
async def submit_tool_result(
    task_id: str,
    request: SubmitToolResultRequest,
    user_id: str = Depends(get_user_id),
):
    """Submit tool execution result."""
    manager = get_tool_proxy_manager()
    success = await manager.submit_result(
        call_id=request.call_id,
        result=request.result,
        success=request.success,
    )

    if not success:
        raise HTTPException(status_code=404, detail="Tool call not found")
    
    return {"status": "submitted", "call_id": request.call_id}


@router.post("/{task_id}/cancel")
async def cancel_task(
    task_id: str,
    user_id: str = Depends(get_user_id),
):
    """Cancel a running task."""
    repo = get_repository(user_id)
    success = await repo.update_task_status(task_id, TaskStatus.CANCELLED)
    if not success:
        raise HTTPException(status_code=404, detail="Task not found")

    manager = get_tool_proxy_manager()
    await manager.cancel_task_calls(task_id)

    return {"status": "cancelled", "task_id": task_id}


@router.post("/{task_id}/confirm")
async def confirm_destructive_action(
    task_id: str,
    request: WorkflowConfirmRequest,
    user_id: str = Depends(get_user_id),
):
    """
    Confirm a destructive action.

    In v2, destructive operations are handled via the safety layer.
    This endpoint allows confirming after a dry-run preview.
    """
    # V2 handles confirmation through re-submitting the request with is_confirmed=True
    # This endpoint is kept for backward compatibility but may not be needed
    return {
        "status": "acknowledged",
        "message": "V2 handles confirmations via re-submission with is_confirmed=True",
    }


@router.get("/{task_id}/metrics")
async def get_task_metrics(
    task_id: str,
    user_id: str = Depends(get_user_id),
):
    """
    Get execution metrics for a task.

    Returns mode, LLM calls, duration, tools filtered count.
    Useful for analytics and cost tracking.
    """
    repo = get_repository(user_id)

    task = await repo.get_task(task_id)
    if not task:
        raise HTTPException(status_code=404, detail="Task not found")

    # Get stored metrics
    metrics = _task_metrics.get(task_id, {})

    # Calculate duration if completed
    duration_seconds = None
    if task.completed_at and task.created_at:
        duration_seconds = (task.completed_at - task.created_at).total_seconds()

    return {
        "task_id": task_id,
        "mode": metrics.get("mode", "unknown"),
        "llm_calls": metrics.get("llm_calls", 0),
        "tools_filtered_count": metrics.get("tools_filtered_count", 0),
        "domain_tags": metrics.get("domain_tags", []),
        "duration_ms": metrics.get("duration_ms", 0),
        "duration_seconds": duration_seconds,
        "status": task.status.value,
        "classifier_called": metrics.get("classifier_called", False),
        "tool_selector_called": metrics.get("tool_selector_called", False),
        "executor_called": metrics.get("executor_called", False),
    }
