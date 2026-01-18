"""
Response DTOs for API endpoints
"""
from pydantic import BaseModel, Field
from typing import Optional, Dict, Any, List
from datetime import datetime


class SessionResponse(BaseModel):
    """Response for session creation"""
    session_id: str
    created_at: datetime
    expires_at: datetime


class FunctionCallInfo(BaseModel):
    """Individual function call information"""
    function_name: str
    function_args: Dict[str, Any] = Field(default_factory=dict)


class ChatResponse(BaseModel):
    """Response for chat messages and function responses"""
    type: str = Field(..., description="Response type: text, function_call, function_calls, error, cancelled")
    request_id: str = Field(..., description="Unique request ID for correlation")
    content: Optional[str] = Field(default=None, description="Text content (if type=text)")
    function_name: Optional[str] = Field(default=None, description="Function name (if type=function_call)")
    function_args: Optional[Dict[str, Any]] = Field(default=None, description="Function arguments (if type=function_call)")
    function_calls: Optional[List[FunctionCallInfo]] = Field(default=None, description="Multiple function calls (if type=function_calls)")
    error: Optional[str] = Field(default=None, description="Error message (if type=error)")


class HealthResponse(BaseModel):
    """Response for health check endpoint"""
    status: str
    version: str
    timestamp: datetime


# ==================== Task API Responses ====================

class ToolCallInfo(BaseModel):
    """Information about a pending tool call"""
    id: str
    function_name: str
    arguments: Dict[str, Any] = Field(default_factory=dict)
    status: str


class StepInfo(BaseModel):
    """Information about a task step"""
    id: str
    index: int
    agent_name: str
    status: str
    requires_confirmation: bool = False
    confirmed: Optional[bool] = None
    tool_name: Optional[str] = None
    error: Optional[str] = None


class TaskResponse(BaseModel):
    """Response for task operations"""
    id: str
    session_id: str
    user_message: str
    status: str
    plan_summary: Optional[str] = None
    result: Optional[str] = None
    error: Optional[str] = None
    created_at: datetime
    updated_at: datetime
    completed_at: Optional[datetime] = None
    steps: List[StepInfo] = Field(default_factory=list)
    awaiting_confirmation: bool = False
    pending_step: Optional[StepInfo] = None
    # 4-path architecture fields
    execution_path: Optional[str] = Field(default=None, description="Which path was used: pre_filter, query_agent, command_agent, workflow, combined_agent")
    workflow_id: Optional[str] = Field(default=None, description="Workflow ID if using workflow path")
    confirmation_message: Optional[str] = Field(default=None, description="Message to show when awaiting_confirmation=True")
    has_pending_tool_calls: bool = Field(default=False, description="Whether there are pending tool calls")


class WorkflowEventInfo(BaseModel):
    """Information about a workflow event"""
    event_type: str
    workflow_id: str
    step_id: Optional[str] = None
    message: Optional[str] = None
    data: Optional[Dict[str, Any]] = None
    timestamp: datetime


class WorkflowConfirmResponse(BaseModel):
    """Response after confirming/cancelling a workflow"""
    workflow_id: str
    status: str = Field(..., description="Status: confirmed, cancelled, completed, failed")
    message: Optional[str] = None
    events: List[WorkflowEventInfo] = Field(default_factory=list)


class PendingToolCallsResponse(BaseModel):
    """Response with pending tool calls for client execution"""
    task_id: str
    pending_calls: List[ToolCallInfo] = Field(default_factory=list)
    has_pending: bool = False


class TaskCreatedResponse(BaseModel):
    """Response when a task is created"""
    task_id: str
    status: str
    message: str = "Task created successfully"


# ==================== Conversations API Responses ====================

class ConversationSummary(BaseModel):
    """Summary of a conversation for list view"""
    id: str
    title: str
    created_at: datetime
    updated_at: datetime


class MessageInfo(BaseModel):
    """Information about a message in a conversation"""
    role: str = Field(..., description="Message role: user, assistant, system")
    content: str
    created_at: datetime


class ConversationDetail(BaseModel):
    """Full conversation with messages"""
    id: str
    title: str
    created_at: datetime
    updated_at: datetime
    messages: List[MessageInfo] = Field(default_factory=list)


# ==================== Feedback API Responses ====================

class FeedbackResponse(BaseModel):
    """Response after submitting feedback"""
    id: str = Field(..., description="Feedback document ID")
    created_at: datetime = Field(..., description="Timestamp when feedback was created")