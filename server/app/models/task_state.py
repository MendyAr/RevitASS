"""
Task State Schema

Framework-independent contract for task lifecycle and state management.
Defines the task state machine and event payloads.
"""
from datetime import datetime
from typing import List, Optional, Dict, Any
from enum import Enum
from pydantic import BaseModel, Field

from .task_plan import TaskPlan, TaskStep, StepStatus


class TaskStatus(str, Enum):
    """Overall task status."""
    PENDING = "pending"
    PLANNING = "planning"
    EXECUTING = "executing"
    AWAITING_CONFIRMATION = "awaiting_confirmation"
    AWAITING_TOOL = "awaiting_tool"
    COMPLETED = "completed"
    FAILED = "failed"
    CANCELLED = "cancelled"


class TaskEventType(str, Enum):
    """Types of events emitted during task execution."""
    TASK_CREATED = "task_created"
    PLAN_GENERATED = "plan_generated"
    STEP_STARTED = "step_started"
    STEP_COMPLETED = "step_completed"
    STEP_FAILED = "step_failed"
    TOOL_CALL_QUEUED = "tool_call_queued"
    TOOL_CALL_COMPLETED = "tool_call_completed"
    CONFIRMATION_REQUIRED = "confirmation_required"
    CONFIRMATION_RECEIVED = "confirmation_received"
    TASK_COMPLETED = "task_completed"
    TASK_FAILED = "task_failed"
    TASK_CANCELLED = "task_cancelled"


class TaskEvent(BaseModel):
    """
    An event emitted during task execution.
    
    Used for:
    - Real-time UI updates (timeline)
    - Audit logging
    - Debugging and observability
    """
    id: str = Field(..., description="Unique event ID")
    task_id: str = Field(..., description="Parent task ID")
    event_type: TaskEventType
    timestamp: datetime = Field(default_factory=datetime.utcnow)
    
    # Context
    step_id: Optional[str] = None
    agent_name: Optional[str] = None
    tool_name: Optional[str] = None
    
    # Payload
    data: Dict[str, Any] = Field(default_factory=dict)
    message: Optional[str] = None
    
    class Config:
        use_enum_values = True


class ToolCallState(BaseModel):
    """
    State of a tool call pending execution.
    """
    id: str
    step_id: str
    function_name: str
    arguments: Dict[str, Any] = Field(default_factory=dict)
    status: str = "pending"  # pending, executing, completed, failed
    result: Optional[str] = None
    error: Optional[str] = None
    queued_at: datetime = Field(default_factory=datetime.utcnow)
    started_at: Optional[datetime] = None
    completed_at: Optional[datetime] = None


class TaskState(BaseModel):
    """
    Complete state of a task at any point in time.
    
    This is the canonical state object that:
    - Agents read to decide next actions
    - Executors update after tool calls
    - UI polls for progress display
    - Gets persisted to database
    """
    # Identity
    id: str = Field(..., description="Unique task ID")
    session_id: str = Field(..., description="Parent session ID")
    
    # Input
    user_message: str = Field(..., description="Original user request")
    project_context: Optional[str] = Field(None, description="Revit project context")
    
    # Status
    status: TaskStatus = TaskStatus.PENDING
    
    # Plan
    plan: Optional[TaskPlan] = None
    
    # Execution tracking
    current_step_id: Optional[str] = None
    pending_tool_calls: List[ToolCallState] = Field(default_factory=list)
    
    # Results
    result: Optional[str] = None
    error: Optional[str] = None
    
    # Events (for timeline/audit)
    events: List[TaskEvent] = Field(default_factory=list)
    
    # Timestamps
    created_at: datetime = Field(default_factory=datetime.utcnow)
    updated_at: datetime = Field(default_factory=datetime.utcnow)
    completed_at: Optional[datetime] = None
    
    # Computed properties
    @property
    def is_complete(self) -> bool:
        return self.status in (TaskStatus.COMPLETED, TaskStatus.FAILED, TaskStatus.CANCELLED)
    
    @property
    def is_awaiting_confirmation(self) -> bool:
        return self.status == TaskStatus.AWAITING_CONFIRMATION
    
    @property
    def is_awaiting_tool(self) -> bool:
        return self.status == TaskStatus.AWAITING_TOOL
    
    @property
    def has_pending_tool_calls(self) -> bool:
        return any(tc.status == "pending" for tc in self.pending_tool_calls)
    
    def add_event(self, event_type: TaskEventType, **kwargs) -> TaskEvent:
        """Add an event to the task history."""
        from uuid import uuid4
        event = TaskEvent(
            id=str(uuid4()),
            task_id=self.id,
            event_type=event_type,
            **kwargs
        )
        self.events.append(event)
        self.updated_at = datetime.utcnow()
        return event
    
    def transition_to(self, new_status: TaskStatus):
        """Transition to a new status with validation."""
        valid_transitions = {
            TaskStatus.PENDING: [TaskStatus.PLANNING, TaskStatus.FAILED, TaskStatus.CANCELLED],
            TaskStatus.PLANNING: [TaskStatus.EXECUTING, TaskStatus.FAILED, TaskStatus.CANCELLED],
            TaskStatus.EXECUTING: [TaskStatus.AWAITING_CONFIRMATION, TaskStatus.AWAITING_TOOL, 
                                   TaskStatus.COMPLETED, TaskStatus.FAILED, TaskStatus.CANCELLED],
            TaskStatus.AWAITING_CONFIRMATION: [TaskStatus.EXECUTING, TaskStatus.CANCELLED],
            TaskStatus.AWAITING_TOOL: [TaskStatus.EXECUTING, TaskStatus.FAILED, TaskStatus.CANCELLED],
        }
        
        allowed = valid_transitions.get(self.status, [])
        if new_status not in allowed:
            raise ValueError(f"Invalid transition from {self.status} to {new_status}")
        
        self.status = new_status
        self.updated_at = datetime.utcnow()
        
        if new_status in (TaskStatus.COMPLETED, TaskStatus.FAILED, TaskStatus.CANCELLED):
            self.completed_at = datetime.utcnow()
    
    def get_pending_confirmation_step(self) -> Optional[TaskStep]:
        """Get the step currently awaiting user confirmation."""
        if self.plan:
            pending = self.plan.get_confirmation_pending_steps()
            return pending[0] if pending else None
        return None
    
    class Config:
        use_enum_values = True


class TaskSummary(BaseModel):
    """
    Lightweight task summary for list views.
    """
    id: str
    session_id: str
    user_message: str
    status: TaskStatus
    plan_summary: Optional[str] = None
    step_count: int = 0
    completed_steps: int = 0
    created_at: datetime
    updated_at: datetime
    
    @classmethod
    def from_task_state(cls, state: TaskState) -> "TaskSummary":
        """Create summary from full task state."""
        plan_summary = state.plan.summary if state.plan else None
        step_count = len(state.plan.steps) if state.plan else 0
        completed_steps = len([
            s for s in (state.plan.steps if state.plan else [])
            if s.status == StepStatus.COMPLETED
        ])
        
        return cls(
            id=state.id,
            session_id=state.session_id,
            user_message=state.user_message,
            status=state.status,
            plan_summary=plan_summary,
            step_count=step_count,
            completed_steps=completed_steps,
            created_at=state.created_at,
            updated_at=state.updated_at,
        )
    
    class Config:
        use_enum_values = True

