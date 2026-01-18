"""
Request DTOs for API endpoints
"""
from pydantic import BaseModel, Field
from typing import Optional, List


class CreateSessionRequest(BaseModel):
    """Request to create a new chat session"""
    project_context: str = Field(..., description="Revit project context information")
    preferred_language: str = Field(default="he", description="Preferred response language (he/en)")


class ChatMessageRequest(BaseModel):
    """Request to send a chat message"""
    session_id: str = Field(..., description="Session ID from create session")
    message: str = Field(default="", description="User message text")
    image_base64: Optional[str] = Field(default=None, description="Optional base64 encoded image")


class FunctionResponseRequest(BaseModel):
    """Request to send function execution result back to AI"""
    session_id: str = Field(..., description="Session ID")
    request_id: str = Field(..., description="Request ID from function_call response")
    function_name: str = Field(..., description="Name of the executed function")
    result: str = Field(..., description="Function execution result as string")


class FunctionResponseItem(BaseModel):
    """Single function response in a batch"""
    function_name: str = Field(..., description="Name of the executed function")
    result: str = Field(..., description="Function execution result as string")


class MultipleFunctionResponsesRequest(BaseModel):
    """Request to send multiple function execution results back to AI

    Per Gemini docs for parallel function calling:
    All function responses must be grouped together in one message.
    """
    session_id: str = Field(..., description="Session ID")
    request_id: str = Field(..., description="Request ID from function_calls response")
    function_responses: List[FunctionResponseItem] = Field(..., description="List of function responses")


class CancelRequest(BaseModel):
    """Request to cancel an ongoing operation"""
    session_id: str = Field(..., description="Session ID")
    request_id: str = Field(..., description="Request ID to cancel")


# ==================== Task API Requests ====================

class CreateTaskRequest(BaseModel):
    """Request to create a new task"""
    session_id: str = Field(..., description="Session ID")
    message: str = Field(..., description="User message/request")
    project_context: Optional[str] = Field(default=None, description="Optional Revit project context")


class SubmitToolResultRequest(BaseModel):
    """Request to submit tool execution result"""
    call_id: str = Field(..., description="Tool call ID")
    result: str = Field(..., description="Tool execution result")
    success: bool = Field(default=True, description="Whether execution succeeded")


class ConfirmStepRequest(BaseModel):
    """Request to confirm a gated step"""
    step_id: str = Field(..., description="Step ID requiring confirmation")
    confirmed: bool = Field(..., description="Whether user confirms the action")


class WorkflowConfirmRequest(BaseModel):
    """Request to confirm or cancel a workflow step"""
    workflow_id: str = Field(..., description="Workflow ID from task response")
    confirmed: bool = Field(..., description="True to proceed, False to cancel")


# ==================== Conversations API Requests ====================

class ResumeConversationRequest(BaseModel):
    """Request to resume an existing conversation"""
    project_context: Optional[str] = Field(default=None, description="Current Revit project context")
    preferred_language: Optional[str] = Field(default="en", description="Preferred response language")


class UpdateConversationRequest(BaseModel):
    """Request to update conversation metadata"""
    title: str = Field(..., description="New title for the conversation")


# ==================== Feedback API Requests ====================

class ContextMessageItem(BaseModel):
    """A message in the feedback context"""
    role: str = Field(..., description="Message role: user or assistant")
    content: str = Field(..., description="Message content")


class SubmitFeedbackRequest(BaseModel):
    """Request to submit feedback on an AI response"""
    conversation_id: str = Field(..., description="Conversation ID")
    message_content: str = Field(..., description="The AI message being rated")
    rating: str = Field(..., description="Rating: positive or negative")
    comment: Optional[str] = Field(default=None, description="Optional user comment")
    context_messages: List[ContextMessageItem] = Field(..., description="Last 10 messages for context")
