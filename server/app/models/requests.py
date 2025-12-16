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
