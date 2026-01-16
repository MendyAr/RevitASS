"""
Integration test to verify all server imports work correctly.
"""
import sys
import os
import asyncio

# Add server directory to path
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


async def _test_imports_async():
    # Test 1: Verify agent system v3 imports
    from app.agents_v3 import (
        StructorLLM,
        get_structor_llm,
        ToolSelector,
        get_tool_selector,
        ConversationManager,
    )
    print('OK Agent system v3 imports')

    # Test 2: Verify tools proxy imports (from agents/)
    from app.agents.tools import (
        get_tool_proxy_manager,
        create_proxy_tools,
        ToolProxyManager,
    )
    print('OK Tool proxy imports')

    # Test 3: Verify database imports
    from app.db import init_db, get_firebase_repository, Task, MessageRole
    from app.db.firebase_repository import FirebaseRepository
    print('OK Database imports')

    # Test 4: Verify API imports
    from app.api.v1.endpoints.tasks import router as tasks_router
    from app.api.v1.endpoints.sessions import router as sessions_router
    from app.api.v1.endpoints.chat import router as chat_router
    print('OK API endpoint imports')

    # Test 5: Verify model imports
    from app.models import TaskPlan, TaskState, TaskStep, TaskEvent, StepType
    from app.models.requests import CreateTaskRequest, SubmitToolResultRequest
    from app.models.responses import TaskResponse, PendingToolCallsResponse
    print('OK Model imports')

    # Test 6: Verify services
    from app.services.telemetry import get_telemetry, init_telemetry
    from app.services.eval_runner import get_eval_runner, EvalRunner
    from app.services.gemini_client import GeminiClient
    print('OK Service imports')

    # Test 7: Verify core
    from app.core.request_context import RequestContext, RequestContextMiddleware
    print('OK Core imports')

    # Test 8: Verify Structor LLM initialization
    llm = get_structor_llm()
    print(f'OK StructorLLM initialized with model: {llm.model_name}')

    # Test 9: Verify tool selector (requires Pinecone API key)
    try:
        tool_selector = get_tool_selector()
        print(f'OK ToolSelector initialized')

        # Test tool selection
        tools = await tool_selector.select("list all walls", top_k=5)
        print(f'OK Tool selection test: found {len(tools)} tools')
        if tools:
            print(f'   Top tools: {[t["name"] for t in tools[:3]]}')
    except Exception as e:
        print(f'SKIP Tool selector test (Pinecone not configured): {e}')

    print('')
    print('All server imports OK!')


def test_imports():
    """Synchronous test wrapper for pytest."""
    asyncio.run(_test_imports_async())


def run_tests():
    asyncio.run(_test_imports_async())


if __name__ == "__main__":
    run_tests()
