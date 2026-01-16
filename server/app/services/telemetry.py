"""
Telemetry Service

OpenTelemetry integration for tracing, metrics, and logging.
Provides observability for agent runs, tool calls, and API requests.
"""
import logging
import time
from typing import Optional, Dict, Any
from contextlib import contextmanager
from functools import wraps
from datetime import datetime

# Try to import OpenTelemetry, gracefully degrade if not available
try:
    from opentelemetry import trace, metrics
    from opentelemetry.sdk.trace import TracerProvider
    from opentelemetry.sdk.metrics import MeterProvider
    from opentelemetry.sdk.trace.export import BatchSpanProcessor, ConsoleSpanExporter
    from opentelemetry.sdk.metrics.export import ConsoleMetricExporter, PeriodicExportingMetricReader
    from opentelemetry.trace import Status, StatusCode
    OTEL_AVAILABLE = True
except ImportError:
    OTEL_AVAILABLE = False
    trace = None
    metrics = None

logger = logging.getLogger(__name__)


class TelemetryService:
    """
    Centralized telemetry service for Structor.
    
    Provides:
    - Distributed tracing for tasks, steps, and tool calls
    - Metrics for latency, error rates, and throughput
    - Structured logging with correlation IDs
    """
    
    _instance: Optional["TelemetryService"] = None
    
    def __init__(self):
        self._tracer = None
        self._meter = None
        self._initialized = False
        
        # Metrics counters
        self._task_counter = None
        self._step_counter = None
        self._tool_call_counter = None
        self._error_counter = None
        
        # Metrics histograms
        self._task_duration = None
        self._step_duration = None
        self._tool_call_duration = None
    
    @classmethod
    def get_instance(cls) -> "TelemetryService":
        """Get or create the singleton telemetry service."""
        if cls._instance is None:
            cls._instance = TelemetryService()
        return cls._instance
    
    def initialize(self, service_name: str = "structor-api", enable_console_export: bool = False):
        """
        Initialize OpenTelemetry tracing and metrics.
        
        Args:
            service_name: Name for this service in traces
            enable_console_export: If True, export to console (for debugging)
        """
        if self._initialized:
            return
        
        if not OTEL_AVAILABLE:
            logger.warning("OpenTelemetry not available. Telemetry disabled.")
            self._initialized = True
            return
        
        try:
            # Setup tracing
            tracer_provider = TracerProvider()
            if enable_console_export:
                tracer_provider.add_span_processor(
                    BatchSpanProcessor(ConsoleSpanExporter())
                )
            trace.set_tracer_provider(tracer_provider)
            self._tracer = trace.get_tracer(service_name)
            
            # Setup metrics
            if enable_console_export:
                reader = PeriodicExportingMetricReader(ConsoleMetricExporter())
                meter_provider = MeterProvider(metric_readers=[reader])
            else:
                meter_provider = MeterProvider()
            metrics.set_meter_provider(meter_provider)
            self._meter = metrics.get_meter(service_name)
            
            # Create metrics
            self._create_metrics()
            
            self._initialized = True
            logger.info(f"Telemetry initialized for service: {service_name}")
            
        except Exception as e:
            logger.error(f"Failed to initialize telemetry: {e}")
            self._initialized = True  # Mark as initialized to prevent retries
    
    def _create_metrics(self):
        """Create metric instruments."""
        if not self._meter:
            return
        
        # Counters
        self._task_counter = self._meter.create_counter(
            name="structor.tasks.total",
            description="Total number of tasks created",
            unit="1"
        )
        
        self._step_counter = self._meter.create_counter(
            name="structor.steps.total",
            description="Total number of steps executed",
            unit="1"
        )
        
        self._tool_call_counter = self._meter.create_counter(
            name="structor.tool_calls.total",
            description="Total number of tool calls",
            unit="1"
        )
        
        self._error_counter = self._meter.create_counter(
            name="structor.errors.total",
            description="Total number of errors",
            unit="1"
        )
        
        # Histograms for duration
        self._task_duration = self._meter.create_histogram(
            name="structor.tasks.duration",
            description="Task execution duration",
            unit="ms"
        )
        
        self._step_duration = self._meter.create_histogram(
            name="structor.steps.duration",
            description="Step execution duration",
            unit="ms"
        )
        
        self._tool_call_duration = self._meter.create_histogram(
            name="structor.tool_calls.duration",
            description="Tool call duration",
            unit="ms"
        )
    
    @contextmanager
    def trace_task(self, task_id: str, session_id: str, user_message: str):
        """
        Create a span for a task execution.
        
        Usage:
            with telemetry.trace_task(task_id, session_id, message) as span:
                # execute task
                span.set_attribute("result", "success")
        """
        start_time = time.time()
        
        if self._tracer:
            with self._tracer.start_as_current_span(
                "task.execute",
                attributes={
                    "task.id": task_id,
                    "session.id": session_id,
                    "task.message_length": len(user_message),
                }
            ) as span:
                try:
                    yield span
                    span.set_status(Status(StatusCode.OK))
                except Exception as e:
                    span.set_status(Status(StatusCode.ERROR, str(e)))
                    span.record_exception(e)
                    self._record_error("task", task_id)
                    raise
                finally:
                    duration_ms = (time.time() - start_time) * 1000
                    if self._task_duration:
                        self._task_duration.record(duration_ms, {"task.id": task_id})
                    if self._task_counter:
                        self._task_counter.add(1, {"status": "completed"})
        else:
            # No-op context manager when telemetry is disabled
            try:
                yield None
            finally:
                if self._task_counter:
                    self._task_counter.add(1, {"status": "completed"})
    
    @contextmanager
    def trace_step(self, step_id: str, task_id: str, agent_name: str):
        """Create a span for a step execution."""
        start_time = time.time()
        
        if self._tracer:
            with self._tracer.start_as_current_span(
                f"step.{agent_name}",
                attributes={
                    "step.id": step_id,
                    "task.id": task_id,
                    "agent.name": agent_name,
                }
            ) as span:
                try:
                    yield span
                    span.set_status(Status(StatusCode.OK))
                except Exception as e:
                    span.set_status(Status(StatusCode.ERROR, str(e)))
                    span.record_exception(e)
                    self._record_error("step", step_id)
                    raise
                finally:
                    duration_ms = (time.time() - start_time) * 1000
                    if self._step_duration:
                        self._step_duration.record(duration_ms, {"agent.name": agent_name})
                    if self._step_counter:
                        self._step_counter.add(1, {"agent.name": agent_name})
        else:
            try:
                yield None
            finally:
                if self._step_counter:
                    self._step_counter.add(1, {"agent.name": agent_name})
    
    @contextmanager
    def trace_tool_call(self, call_id: str, function_name: str, step_id: str = None):
        """Create a span for a tool call execution."""
        start_time = time.time()
        
        if self._tracer:
            with self._tracer.start_as_current_span(
                f"tool.{function_name}",
                attributes={
                    "tool_call.id": call_id,
                    "tool.function_name": function_name,
                    "step.id": step_id or "",
                }
            ) as span:
                try:
                    yield span
                    span.set_status(Status(StatusCode.OK))
                except Exception as e:
                    span.set_status(Status(StatusCode.ERROR, str(e)))
                    span.record_exception(e)
                    self._record_error("tool_call", function_name)
                    raise
                finally:
                    duration_ms = (time.time() - start_time) * 1000
                    if self._tool_call_duration:
                        self._tool_call_duration.record(duration_ms, {"tool.function_name": function_name})
                    if self._tool_call_counter:
                        self._tool_call_counter.add(1, {"tool.function_name": function_name})
        else:
            try:
                yield None
            finally:
                if self._tool_call_counter:
                    self._tool_call_counter.add(1, {"tool.function_name": function_name})
    
    def _record_error(self, error_type: str, identifier: str):
        """Record an error metric."""
        if self._error_counter:
            self._error_counter.add(1, {"error.type": error_type, "error.identifier": identifier})
    
    def record_event(self, name: str, attributes: Dict[str, Any] = None):
        """Record an event on the current span."""
        if self._tracer and OTEL_AVAILABLE:
            span = trace.get_current_span()
            if span:
                span.add_event(name, attributes=attributes or {})


def trace_function(name: str = None):
    """
    Decorator to trace a function execution.
    
    Usage:
        @trace_function("my.operation")
        async def my_function():
            ...
    """
    def decorator(func):
        span_name = name or f"{func.__module__}.{func.__name__}"
        
        @wraps(func)
        async def async_wrapper(*args, **kwargs):
            telemetry = TelemetryService.get_instance()
            if telemetry._tracer:
                with telemetry._tracer.start_as_current_span(span_name):
                    return await func(*args, **kwargs)
            return await func(*args, **kwargs)
        
        @wraps(func)
        def sync_wrapper(*args, **kwargs):
            telemetry = TelemetryService.get_instance()
            if telemetry._tracer:
                with telemetry._tracer.start_as_current_span(span_name):
                    return func(*args, **kwargs)
            return func(*args, **kwargs)
        
        import asyncio
        if asyncio.iscoroutinefunction(func):
            return async_wrapper
        return sync_wrapper
    
    return decorator


# Global telemetry instance
def get_telemetry() -> TelemetryService:
    """Get the global telemetry service instance."""
    return TelemetryService.get_instance()


def init_telemetry(service_name: str = "structor-api", enable_console: bool = False):
    """Initialize the global telemetry service."""
    telemetry = get_telemetry()
    telemetry.initialize(service_name, enable_console)
    return telemetry

