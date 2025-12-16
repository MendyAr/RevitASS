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
