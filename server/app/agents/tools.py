"""
ADK Tool Proxy Layer

Converts existing tool definitions to ADK FunctionTools that proxy
execution to the Revit client via a queue-based mechanism.
"""
import asyncio
import logging
from typing import Dict, List, Any, Optional, Callable
from dataclasses import dataclass, field
from datetime import datetime
from uuid import uuid4
from enum import Enum

from google.adk.tools import FunctionTool

logger = logging.getLogger(__name__)


class ToolCallStatus(Enum):
    """Status of a queued tool call."""
    PENDING = "pending"
    EXECUTING = "executing"
    COMPLETED = "completed"
    FAILED = "failed"
    TIMEOUT = "timeout"


@dataclass
class QueuedToolCall:
    """A tool call queued for client execution."""
    id: str
    task_id: str
    step_id: Optional[str]
    function_name: str
    arguments: Dict[str, Any]
    status: ToolCallStatus = ToolCallStatus.PENDING
    result: Optional[str] = None
    error: Optional[str] = None
    created_at: datetime = field(default_factory=datetime.utcnow)
    completed_at: Optional[datetime] = None
    _completion_event: asyncio.Event = field(default_factory=asyncio.Event)
    
    def __post_init__(self):
        # Ensure event is created
        if not hasattr(self, '_completion_event') or self._completion_event is None:
            self._completion_event = asyncio.Event()


class ToolProxyManager:
    """
    Manages the queue of tool calls waiting for client execution.
    
    Flow:
    1. ADK agent calls a tool
    2. Tool proxy queues the call and waits
    3. Client polls for pending calls
    4. Client executes in Revit and submits result
    5. Tool proxy receives result and returns to ADK
    
    If client doesn't respond within timeout, returns a helpful error message
    so the agent can inform the user instead of hanging forever.
    """
    
    # Timeout for waiting on client - enough time for Revit operations
    CLIENT_TIMEOUT_SECONDS = 60.0
    
    def __init__(self, default_timeout: float = 15.0):
        self._pending_calls: Dict[str, QueuedToolCall] = {}
        self._calls_by_task: Dict[str, List[str]] = {}
        self._default_timeout = default_timeout
        self._lock = asyncio.Lock()
    
    async def queue_tool_call(
        self,
        task_id: str,
        function_name: str,
        arguments: Dict[str, Any],
        step_id: Optional[str] = None,
    ) -> str:
        """
        Queue a tool call for client execution.
        
        Returns:
            call_id: Unique identifier for tracking
        """
        call_id = str(uuid4())
        
        call = QueuedToolCall(
            id=call_id,
            task_id=task_id,
            step_id=step_id,
            function_name=function_name,
            arguments=arguments,
        )
        
        async with self._lock:
            self._pending_calls[call_id] = call
            if task_id not in self._calls_by_task:
                self._calls_by_task[task_id] = []
            self._calls_by_task[task_id].append(call_id)
        
        logger.info(f"Queued tool call {call_id}: {function_name} for task {task_id}")
        return call_id
    
    async def wait_for_result(
        self,
        call_id: str,
        timeout: Optional[float] = None,
    ) -> str:
        """
        Wait for a tool call to complete and return the result.
        
        Raises:
            TimeoutError: If the call times out
            RuntimeError: If the call failed
        """
        timeout = timeout or self._default_timeout
        
        call = self._pending_calls.get(call_id)
        if not call:
            raise ValueError(f"Unknown call_id: {call_id}")
        
        try:
            await asyncio.wait_for(call._completion_event.wait(), timeout=timeout)
        except asyncio.TimeoutError:
            call.status = ToolCallStatus.TIMEOUT
            raise TimeoutError(f"Tool call {call_id} timed out after {timeout}s")
        
        if call.status == ToolCallStatus.FAILED:
            raise RuntimeError(f"Tool call failed: {call.error}")
        
        return call.result or ""
    
    async def get_pending_calls(self, task_id: str) -> List[Dict[str, Any]]:
        """
        Get all pending tool calls for a task.
        
        Called by the client to poll for work.
        """
        async with self._lock:
            call_ids = self._calls_by_task.get(task_id, [])
            pending = []
            
            for call_id in call_ids:
                call = self._pending_calls.get(call_id)
                if call and call.status == ToolCallStatus.PENDING:
                    # Mark as executing
                    call.status = ToolCallStatus.EXECUTING
                    pending.append({
                        "id": call.id,
                        "function_name": call.function_name,
                        "arguments": call.arguments,
                    })
            
            return pending

    async def has_pending_calls(self, task_id: str) -> bool:
        """
        Check whether a task has any pending tool calls.

        Pending means the call has not yet been handed to the client.
        """
        async with self._lock:
            call_ids = self._calls_by_task.get(task_id, [])
            for call_id in call_ids:
                call = self._pending_calls.get(call_id)
                if call and call.status == ToolCallStatus.PENDING:
                    return True
            return False
    
    async def submit_result(
        self,
        call_id: str,
        result: str,
        success: bool = True,
        error: Optional[str] = None,
    ) -> bool:
        """
        Submit the result of a tool call execution.
        
        Called by the client after executing in Revit.
        """
        call = self._pending_calls.get(call_id)
        if not call:
            logger.warning(f"Result submitted for unknown call_id: {call_id}")
            return False
        
        call.completed_at = datetime.utcnow()
        
        if success:
            call.status = ToolCallStatus.COMPLETED
            call.result = result
            logger.info(f"Tool call {call_id} completed successfully")
        else:
            call.status = ToolCallStatus.FAILED
            call.error = error or result
            logger.warning(f"Tool call {call_id} failed: {call.error}")
        
        call._completion_event.set()
        return True
    
    async def cancel_task_calls(self, task_id: str):
        """Cancel all pending calls for a task."""
        async with self._lock:
            call_ids = self._calls_by_task.get(task_id, [])
            for call_id in call_ids:
                call = self._pending_calls.get(call_id)
                if call and call.status in (ToolCallStatus.PENDING, ToolCallStatus.EXECUTING):
                    call.status = ToolCallStatus.FAILED
                    call.error = "Task cancelled"
                    call._completion_event.set()
            
            # Clean up
            for call_id in call_ids:
                self._pending_calls.pop(call_id, None)
            self._calls_by_task.pop(task_id, None)
    
    def cleanup_completed(self, max_age_seconds: float = 300):
        """Remove completed calls older than max_age_seconds."""
        now = datetime.utcnow()
        to_remove = []
        
        for call_id, call in self._pending_calls.items():
            if call.status in (ToolCallStatus.COMPLETED, ToolCallStatus.FAILED, ToolCallStatus.TIMEOUT):
                if call.completed_at:
                    age = (now - call.completed_at).total_seconds()
                    if age > max_age_seconds:
                        to_remove.append(call_id)
        
        for call_id in to_remove:
            call = self._pending_calls.pop(call_id, None)
            if call:
                task_ids = [t for t, calls in self._calls_by_task.items() if call_id in calls]
                for task_id in task_ids:
                    if call_id in self._calls_by_task.get(task_id, []):
                        self._calls_by_task[task_id].remove(call_id)


# Global tool proxy manager instance
_tool_proxy_manager: Optional[ToolProxyManager] = None


def get_tool_proxy_manager() -> ToolProxyManager:
    """Get or create the global tool proxy manager."""
    global _tool_proxy_manager
    if _tool_proxy_manager is None:
        _tool_proxy_manager = ToolProxyManager()
    return _tool_proxy_manager


def create_proxy_tool(tool_def: Dict[str, Any]) -> FunctionTool:
    """
    Convert an existing tool definition to an ADK FunctionTool.
    
    The tool proxies execution to the client via the ToolProxyManager.
    
    Args:
        tool_def: Tool definition dict with name, description, parameters
        
    Returns:
        ADK FunctionTool that proxies execution
    """
    tool_name = tool_def["name"]
    tool_description = tool_def["description"]
    tool_parameters = tool_def.get("parameters", {})
    
    # Create the proxy function with proper docstring for ADK
    async def proxy_executor(tool_context, **kwargs) -> str:
        """Execute tool via proxy to Revit client."""
        from ..core.request_context import RequestContext
        from ..db import get_repository, TaskStatus

        manager = get_tool_proxy_manager()

        # Get task_id and user_id from request context (set by tasks.py endpoint)
        task_id = RequestContext.get_task_id() or "unknown"
        device_id = RequestContext.get_user_id()

        step_id = None
        if hasattr(tool_context, 'state') and tool_context.state:
            step_id = tool_context.state.get("current_step_id")

        logger.info(f"Tool {tool_name} called with task_id={task_id}, args={kwargs}")

        # Queue the call
        call_id = await manager.queue_tool_call(
            task_id=task_id,
            function_name=tool_name,
            arguments=kwargs,
            step_id=step_id,
        )

        # Update task status BEFORE blocking on wait_for_result
        # This allows client to see "awaiting_tool" status immediately
        if device_id and task_id != "unknown":
            try:
                repo = get_repository(device_id)
                repo.update_task_status(task_id, TaskStatus.AWAITING_TOOL)
                logger.info(f"Task {task_id} status updated to AWAITING_TOOL")
            except Exception as e:
                logger.warning(f"Failed to update task status (non-fatal): {e}")

        # Wait for result - client can now see has_pending_tool_calls=true
        try:
            result = await manager.wait_for_result(call_id, timeout=60.0)
            logger.info(f"Tool {tool_name} completed successfully")
            return result
        except TimeoutError:
            logger.warning(f"Tool {tool_name} timed out - Revit client not responding")
            # Return error that agent can communicate to user
            return f"ERROR: The Revit client did not respond in time. Please ensure Revit is running with the Structor plugin active and try again. (Tool: {tool_name})"
        except RuntimeError as e:
            logger.error(f"Tool {tool_name} failed: {e}")
            return f"ERROR: Tool execution failed - {str(e)}"
    
    # Set function metadata for ADK to pick up
    proxy_executor.__name__ = tool_name
    proxy_executor.__doc__ = tool_description
    
    # Create FunctionTool with just the func parameter (ADK extracts name/description from function)
    return FunctionTool(func=proxy_executor)


def create_proxy_tools(tool_defs: List[Dict[str, Any]]) -> List[FunctionTool]:
    """
    Convert a list of tool definitions to ADK FunctionTools.
    
    Args:
        tool_defs: List of tool definition dicts
        
    Returns:
        List of ADK FunctionTools
    """
    return [create_proxy_tool(tool_def) for tool_def in tool_defs]
