"""
Task Plan Schema

Framework-independent contract for task planning and execution.
Defines the plan structure that agents produce and executors consume.
"""
from datetime import datetime
from typing import List, Optional, Dict, Any
from enum import Enum
from pydantic import BaseModel, Field


class StepType(str, Enum):
    """Type of step in a task plan."""
    QUERY = "query"
    COMMAND = "command"
    CONFIRMATION = "confirmation"
    PARALLEL_GROUP = "parallel_group"


class StepStatus(str, Enum):
    """Execution status of a step."""
    PENDING = "pending"
    RUNNING = "running"
    AWAITING_TOOL = "awaiting_tool"
    AWAITING_CONFIRMATION = "awaiting_confirmation"
    COMPLETED = "completed"
    FAILED = "failed"
    SKIPPED = "skipped"


class ConfirmationGate(BaseModel):
    """
    A confirmation gate that requires user approval before proceeding.
    
    Used for destructive operations or bulk modifications.
    """
    required: bool = False
    message: Optional[str] = None
    dry_run_completed: bool = False
    user_confirmed: Optional[bool] = None
    confirmed_at: Optional[datetime] = None


class ToolCallSpec(BaseModel):
    """
    Specification for a tool call within a step.
    """
    function_name: str
    arguments: Dict[str, Any] = Field(default_factory=dict)
    expected_output_schema: Optional[Dict[str, Any]] = None


class TaskStep(BaseModel):
    """
    A single step in a task plan.
    
    Steps can be queries (read-only), commands (write), or confirmation gates.
    Steps can declare dependencies on other steps and form parallel groups.
    """
    id: str = Field(..., description="Unique step identifier")
    index: int = Field(..., description="Execution order index")
    step_type: StepType = Field(..., description="Type: query, command, or confirmation")
    agent_name: str = Field(..., description="Agent responsible for this step")
    
    # Tool execution
    tool_call: Optional[ToolCallSpec] = None
    
    # Dependencies and parallelization
    depends_on: List[str] = Field(default_factory=list, description="Step IDs this depends on")
    parallel_group: Optional[str] = Field(None, description="Group ID for parallel execution")
    execution_mode: str = Field("sequential", description="sequential or parallel")
    
    # Confirmation
    confirmation_gate: Optional[ConfirmationGate] = None
    
    # Status tracking
    status: StepStatus = StepStatus.PENDING
    started_at: Optional[datetime] = None
    completed_at: Optional[datetime] = None
    
    # Results
    input_data: Optional[Dict[str, Any]] = None
    output_data: Optional[Dict[str, Any]] = None
    error: Optional[str] = None
    
    class Config:
        use_enum_values = True


class TaskPlan(BaseModel):
    """
    A complete task plan produced by the planner agent.
    
    Contains:
    - Summary of what will be done
    - Ordered list of steps with dependencies
    - Confirmation gates for safety
    """
    id: str = Field(..., description="Unique plan identifier")
    task_id: str = Field(..., description="Parent task ID")
    version: int = Field(1, description="Plan version for replanning")
    
    # Plan content
    summary: str = Field(..., description="Human-readable plan summary")
    steps: List[TaskStep] = Field(default_factory=list)
    
    # Metadata
    created_at: datetime = Field(default_factory=datetime.utcnow)
    created_by_agent: str = Field("Router", description="Agent that created the plan")
    
    # Execution tracking
    current_step_index: int = 0
    is_complete: bool = False
    has_errors: bool = False
    
    def get_next_steps(self) -> List[TaskStep]:
        """Get the next steps to execute (respecting dependencies and parallelization)."""
        pending = [s for s in self.steps if s.status == StepStatus.PENDING]
        completed_ids = {s.id for s in self.steps if s.status == StepStatus.COMPLETED}
        
        ready = []
        for step in pending:
            # Check all dependencies are satisfied
            if all(dep_id in completed_ids for dep_id in step.depends_on):
                ready.append(step)
        
        # Group by parallel_group if applicable
        if ready:
            first_group = ready[0].parallel_group
            if first_group:
                return [s for s in ready if s.parallel_group == first_group]
            else:
                return [ready[0]]  # Sequential: return only first
        
        return []
    
    def get_confirmation_pending_steps(self) -> List[TaskStep]:
        """Get steps awaiting user confirmation."""
        return [
            s for s in self.steps 
            if s.status == StepStatus.AWAITING_CONFIRMATION
            and s.confirmation_gate 
            and s.confirmation_gate.required
            and s.confirmation_gate.user_confirmed is None
        ]
    
    def update_step_status(self, step_id: str, status: StepStatus, output: Optional[Dict] = None, error: Optional[str] = None):
        """Update a step's status and optionally its output."""
        for step in self.steps:
            if step.id == step_id:
                step.status = status
                if status == StepStatus.RUNNING:
                    step.started_at = datetime.utcnow()
                if status in (StepStatus.COMPLETED, StepStatus.FAILED, StepStatus.SKIPPED):
                    step.completed_at = datetime.utcnow()
                if output:
                    step.output_data = output
                if error:
                    step.error = error
                    self.has_errors = True
                break
        
        # Check if plan is complete
        if all(s.status in (StepStatus.COMPLETED, StepStatus.SKIPPED, StepStatus.FAILED) for s in self.steps):
            self.is_complete = True
    
    class Config:
        use_enum_values = True

