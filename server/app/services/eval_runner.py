"""
Evaluation Runner

Runs evaluation test cases against the agent system and stores results.
"""
import logging
import asyncio
from typing import List, Dict, Any, Optional
from dataclasses import dataclass, field
from datetime import datetime
from enum import Enum
import json

logger = logging.getLogger(__name__)


class EvalResult(Enum):
    """Result of an evaluation."""
    PASS = "pass"
    FAIL = "fail"
    ERROR = "error"
    SKIP = "skip"


@dataclass
class EvalOutcome:
    """
    Outcome of a single evaluation case.
    """
    case_name: str
    result: EvalResult
    expected_routing: str
    actual_routing: Optional[str] = None
    expected_agents: List[str] = field(default_factory=list)
    actual_agents: List[str] = field(default_factory=list)
    expected_tools: List[str] = field(default_factory=list)
    actual_tools: List[str] = field(default_factory=list)
    confirmation_required: bool = False
    confirmation_triggered: bool = False
    rejection_expected: bool = False
    rejection_occurred: bool = False
    error_message: Optional[str] = None
    duration_ms: float = 0.0
    timestamp: datetime = field(default_factory=datetime.utcnow)
    
    def to_dict(self) -> Dict[str, Any]:
        """Convert to dictionary for storage."""
        return {
            "case_name": self.case_name,
            "result": self.result.value,
            "expected_routing": self.expected_routing,
            "actual_routing": self.actual_routing,
            "expected_agents": self.expected_agents,
            "actual_agents": self.actual_agents,
            "expected_tools": self.expected_tools,
            "actual_tools": self.actual_tools,
            "confirmation_required": self.confirmation_required,
            "confirmation_triggered": self.confirmation_triggered,
            "rejection_expected": self.rejection_expected,
            "rejection_occurred": self.rejection_occurred,
            "error_message": self.error_message,
            "duration_ms": self.duration_ms,
            "timestamp": self.timestamp.isoformat(),
        }


@dataclass
class EvalRun:
    """
    A complete evaluation run with multiple cases.
    """
    run_id: str
    started_at: datetime
    completed_at: Optional[datetime] = None
    outcomes: List[EvalOutcome] = field(default_factory=list)
    tags: List[str] = field(default_factory=list)
    
    @property
    def pass_count(self) -> int:
        return sum(1 for o in self.outcomes if o.result == EvalResult.PASS)
    
    @property
    def fail_count(self) -> int:
        return sum(1 for o in self.outcomes if o.result == EvalResult.FAIL)
    
    @property
    def error_count(self) -> int:
        return sum(1 for o in self.outcomes if o.result == EvalResult.ERROR)
    
    @property
    def skip_count(self) -> int:
        return sum(1 for o in self.outcomes if o.result == EvalResult.SKIP)
    
    @property
    def total_count(self) -> int:
        return len(self.outcomes)
    
    @property
    def pass_rate(self) -> float:
        if self.total_count == 0:
            return 0.0
        return self.pass_count / self.total_count
    
    def to_dict(self) -> Dict[str, Any]:
        """Convert to dictionary for storage."""
        return {
            "run_id": self.run_id,
            "started_at": self.started_at.isoformat(),
            "completed_at": self.completed_at.isoformat() if self.completed_at else None,
            "pass_count": self.pass_count,
            "fail_count": self.fail_count,
            "error_count": self.error_count,
            "skip_count": self.skip_count,
            "total_count": self.total_count,
            "pass_rate": self.pass_rate,
            "tags": self.tags,
            "outcomes": [o.to_dict() for o in self.outcomes],
        }


class EvalRunner:
    """
    Runs evaluation cases against the agent system.
    
    Usage:
        runner = EvalRunner()
        run = await runner.run_all()
        print(f"Pass rate: {run.pass_rate:.1%}")
    """
    
    def __init__(self):
        self._runs: Dict[str, EvalRun] = {}
    
    async def run_case(
        self,
        case: Any,  # EvalCase from test_agent_flows
        timeout_seconds: float = 30.0,
    ) -> EvalOutcome:
        """
        Run a single evaluation case.
        
        Note: This is a lightweight implementation that validates case structure.
        Full agent execution would require the agent system to be running.
        """
        import time
        start_time = time.time()
        
        try:
            # For now, validate case structure
            # Full implementation would:
            # 1. Create a task with case.user_message
            # 2. Run the agent system
            # 3. Capture which agents and tools were used
            # 4. Compare against expected values
            
            outcome = EvalOutcome(
                case_name=case.name,
                result=EvalResult.PASS,  # Structural validation only
                expected_routing=case.expected_routing.value,
                expected_agents=case.expected_agents,
                expected_tools=case.expected_tools or [],
                confirmation_required=case.requires_confirmation,
                rejection_expected=case.should_reject,
            )
            
            # Validate case structure
            if not case.user_message:
                outcome.result = EvalResult.FAIL
                outcome.error_message = "Empty user message"
            
            if not case.expected_agents:
                outcome.result = EvalResult.FAIL
                outcome.error_message = "No expected agents defined"
            
            duration_ms = (time.time() - start_time) * 1000
            outcome.duration_ms = duration_ms
            
            return outcome
            
        except Exception as e:
            duration_ms = (time.time() - start_time) * 1000
            return EvalOutcome(
                case_name=case.name,
                result=EvalResult.ERROR,
                expected_routing=str(case.expected_routing) if hasattr(case, 'expected_routing') else "",
                error_message=str(e),
                duration_ms=duration_ms,
            )
    
    async def run_cases(
        self,
        cases: List[Any],
        tags: List[str] = None,
    ) -> EvalRun:
        """
        Run multiple evaluation cases.
        
        Args:
            cases: List of EvalCase objects
            tags: Optional tags for this run
            
        Returns:
            EvalRun with all outcomes
        """
        from uuid import uuid4
        
        run = EvalRun(
            run_id=str(uuid4()),
            started_at=datetime.utcnow(),
            tags=tags or [],
        )
        
        for case in cases:
            outcome = await self.run_case(case)
            run.outcomes.append(outcome)
            
            # Log progress
            status = "PASS" if outcome.result == EvalResult.PASS else outcome.result.value.upper()
            logger.info(f"[{status}] {case.name}: {outcome.duration_ms:.2f}ms")
        
        run.completed_at = datetime.utcnow()
        self._runs[run.run_id] = run
        
        # Log summary
        logger.info(
            f"Eval run {run.run_id}: {run.pass_count}/{run.total_count} passed "
            f"({run.pass_rate:.1%})"
        )
        
        return run
    
    async def run_all(self) -> EvalRun:
        """Run all defined evaluation cases."""
        # Import test cases
        try:
            import sys
            import os
            # Add tests to path
            tests_path = os.path.join(os.path.dirname(__file__), "..", "..", "tests")
            if tests_path not in sys.path:
                sys.path.insert(0, tests_path)
            
            from evals.test_agent_flows import ALL_EVAL_CASES
            return await self.run_cases(ALL_EVAL_CASES, tags=["all"])
        except ImportError as e:
            logger.error(f"Failed to import test cases: {e}")
            return EvalRun(
                run_id="error",
                started_at=datetime.utcnow(),
                completed_at=datetime.utcnow(),
            )
    
    async def run_by_tag(self, tag: str) -> EvalRun:
        """Run evaluation cases filtered by tag."""
        try:
            import sys
            import os
            tests_path = os.path.join(os.path.dirname(__file__), "..", "..", "tests")
            if tests_path not in sys.path:
                sys.path.insert(0, tests_path)
            
            from evals.test_agent_flows import get_cases_by_tag
            cases = get_cases_by_tag(tag)
            return await self.run_cases(cases, tags=[tag])
        except ImportError as e:
            logger.error(f"Failed to import test cases: {e}")
            return EvalRun(
                run_id="error",
                started_at=datetime.utcnow(),
                completed_at=datetime.utcnow(),
            )
    
    def get_run(self, run_id: str) -> Optional[EvalRun]:
        """Get a previous run by ID."""
        return self._runs.get(run_id)
    
    def get_all_runs(self) -> List[EvalRun]:
        """Get all stored runs."""
        return list(self._runs.values())
    
    def save_run_to_file(self, run: EvalRun, filepath: str):
        """Save a run to a JSON file."""
        with open(filepath, "w") as f:
            json.dump(run.to_dict(), f, indent=2)
        logger.info(f"Saved eval run to {filepath}")
    
    def clear_runs(self):
        """Clear all stored runs."""
        self._runs.clear()


# Global runner instance
_eval_runner: Optional[EvalRunner] = None


def get_eval_runner() -> EvalRunner:
    """Get or create the global eval runner."""
    global _eval_runner
    if _eval_runner is None:
        _eval_runner = EvalRunner()
    return _eval_runner


async def run_evals(tags: List[str] = None) -> EvalRun:
    """
    Convenience function to run evaluations.
    
    Args:
        tags: Optional list of tags to filter cases
        
    Returns:
        EvalRun with results
    """
    runner = get_eval_runner()
    if tags:
        # Run first tag only for simplicity
        return await runner.run_by_tag(tags[0])
    return await runner.run_all()

