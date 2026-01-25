"""
Structor LLM - Single Gemini model with embedding-based tool selection.

Uses:
- Pinecone for tool selection (top 30 based on query similarity)
- Gemini Chat API for automatic thought signature handling
- Tool proxy pattern for Revit client execution
"""
import logging
from typing import Dict, Any, List, Optional
from collections import OrderedDict

from google import genai
from google.genai import types

from ..config import settings
from .tool_selector import get_tool_selector
from .conversation import ConversationManager
from .prompts import SYSTEM_PROMPT
from ..agents.tools import get_tool_proxy_manager

logger = logging.getLogger(__name__)


class StructorLLM:
    """
    Single Gemini LLM with embedding-based tool selection.

    Flow:
    1. Select top 30 tools via Pinecone based on query
    2. Create/get Chat session with those tools
    3. Send message and handle function calling loop
    4. Execute tools via proxy to Revit client
    5. Return final response
    """

    # Timeout for tool execution (Revit operations can be slow)
    TOOL_TIMEOUT_SECONDS = 60.0

    # Maximum cached chat sessions (LRU eviction when exceeded)
    MAX_CACHED_CHATS = 100

    def __init__(self):
        self.client = genai.Client()
        self.model_name = settings.GEMINI_MODEL.strip()
        self.tool_selector = get_tool_selector()
        self._chats: OrderedDict[str, Any] = OrderedDict()  # LRU cache

        logger.info(f"StructorLLM initialized with model: {self.model_name}")

    def _build_tools(self, tool_declarations: List[Dict]) -> List[types.Tool]:
        """Build Gemini tools from tool declarations."""
        function_declarations = []
        for tool in tool_declarations:
            func_decl = {
                "name": tool["name"],
                "description": tool["description"],
                "parameters": tool["parameters"]
            }
            function_declarations.append(func_decl)
        return [types.Tool(function_declarations=function_declarations)]

    def _get_config(
        self,
        tools: List[Dict],
        system_prompt: str
    ) -> types.GenerateContentConfig:
        """Get generation config with selected tools and thinking enabled."""
        return types.GenerateContentConfig(
            tools=self._build_tools(tools),
            system_instruction=system_prompt,
            # Disable automatic function calling - we handle execution via proxy
            automatic_function_calling=types.AutomaticFunctionCallingConfig(disable=True),
            # Enable thinking with medium level for balanced reasoning
            thinking_config=types.ThinkingConfig(thinking_level="medium")
        )

    def _get_chat(
        self,
        session_id: str,
        tools: List[Dict],
        system_prompt: str,
        history: Optional[List[types.Content]] = None
    ) -> Any:
        """
        Get or create chat session for a conversation.

        Uses session_id as the sole cache key to preserve context across
        tool selection changes. When tools change, we recreate the chat
        but seed it with the full conversation history to maintain context.

        Uses LRU eviction to prevent unbounded memory growth.
        """
        # Use session_id only as cache key - tools may change but context should persist
        cache_key = session_id
        history_len = len(history) if history else 0

        # Check if we need to recreate (new session or history grew)
        existing_chat = self._chats.get(cache_key)
        needs_recreation = (
            existing_chat is None or
            # Recreate if history is longer (new messages added)
            getattr(existing_chat, '_history_len', 0) < history_len
        )

        if needs_recreation:
            # LRU eviction: remove oldest entries if at capacity
            while len(self._chats) >= self.MAX_CACHED_CHATS:
                evicted_key, _ = self._chats.popitem(last=False)
                logger.debug(f"LRU evicted chat: {evicted_key}")

            config = self._get_config(tools, system_prompt)
            chat = self.client.chats.create(
                model=self.model_name,
                config=config,
                history=history or []  # Seed with full conversation history
            )
            # Track history length for recreation check
            chat._history_len = history_len
            self._chats[cache_key] = chat
            logger.info(f"Created chat for session {session_id} with {len(tools)} tools, {history_len} history items (cache size: {len(self._chats)})")
        else:
            # Move to end (most recently used)
            self._chats.move_to_end(cache_key)

        return self._chats[cache_key]

    async def process(
        self,
        session_id: str,
        user_message: str,
        task_id: str,
        history: Optional[List[types.Content]] = None,
        conversation: Optional[ConversationManager] = None,
        system_prompt: str = SYSTEM_PROMPT,
        top_k_tools: int = 30
    ) -> Dict[str, Any]:
        """
        Process a user message with embedding-based tool selection.

        Args:
            session_id: Session identifier
            user_message: User's natural language message
            task_id: Task ID for tool proxy tracking
            history: Conversation history from Data Connect (Gemini Content objects)
            conversation: Optional conversation manager for history
            system_prompt: System prompt to use
            top_k_tools: Number of tools to select (default 30)

        Returns:
            Dict with 'response', 'function_calls', 'tools_used', and 'token_usage'
        """
        try:
            # 1. Select relevant tools using Pinecone with conversation context
            # Extract text from history for context-aware tool selection
            history_texts = None
            if history:
                history_texts = []
                for content in history:
                    if content.parts:
                        for part in content.parts:
                            if hasattr(part, 'text') and part.text:
                                history_texts.append(part.text)

            logger.info(f"Selecting top {top_k_tools} tools for: '{user_message[:50]}...' (with {len(history_texts) if history_texts else 0} history messages)")
            selected_tools = await self.tool_selector.select(
                user_message,
                top_k=top_k_tools,
                history=history_texts
            )
            logger.info(f"Selected tools: {[t['name'] for t in selected_tools[:5]]}...")

            # 2. Get chat with selected tools AND conversation history
            chat = self._get_chat(session_id, selected_tools, system_prompt, history)

            # 3. Send user message
            response = chat.send_message(user_message)

            # Handle empty response with retry
            if not self._has_content(response):
                logger.warning("Empty response from Gemini, retrying once...")
                response = chat.send_message(user_message)
                if not self._has_content(response):
                    logger.error("Empty response after retry")
                    return {
                        "response": "I encountered an issue processing your request. Please try again.",
                        "function_calls": [],
                        "tools_used": [t["name"] for t in selected_tools],
                        "token_usage": {},
                        "error": "Empty response from model"
                    }

            # 4. Handle function calling loop
            executed_functions = []
            while self._has_function_calls(response):
                function_calls = self._extract_function_calls(response)

                # Execute tools via proxy - returns structured results with success/error
                tool_results = await self._execute_tools(task_id, function_calls)
                executed_functions.extend(tool_results)

                # Extract result strings for sending back to LLM
                results = [tr["result"] if tr["success"] else f"ERROR: {tr.get('error', tr['result'])}"
                           for tr in tool_results]

                # Send function responses back
                response_parts = [
                    types.Part.from_function_response(
                        name=fc["name"],
                        response={"result": result}
                    )
                    for fc, result in zip(function_calls, results)
                ]
                response = chat.send_message(response_parts)

            # 5. Extract final text response
            final_text = self._extract_text(response)

            # 6. Extract token usage from response
            token_usage = {}
            if hasattr(response, 'usage_metadata') and response.usage_metadata:
                token_usage = {
                    "prompt_token_count": getattr(response.usage_metadata, 'prompt_token_count', 0),
                    "candidates_token_count": getattr(response.usage_metadata, 'candidates_token_count', 0),
                    "cached_content_token_count": getattr(response.usage_metadata, 'cached_content_token_count', 0),
                    "total_token_count": getattr(response.usage_metadata, 'total_token_count', 0),
                }
                logger.info(
                    f"Token usage - prompt: {token_usage['prompt_token_count']}, "
                    f"output: {token_usage['candidates_token_count']}, "
                    f"cached: {token_usage['cached_content_token_count']}, "
                    f"total: {token_usage['total_token_count']}"
                )

            # 7. Save conversation if manager provided
            if conversation:
                conversation.add_user_message(user_message)
                if response.candidates and response.candidates[0].content:
                    conversation.add_model_response(response.candidates[0].content)

            return {
                "response": final_text,
                "function_calls": executed_functions,
                "tools_used": [t["name"] for t in selected_tools],
                "token_usage": token_usage
            }

        except Exception as e:
            logger.error(f"Error processing message: {e}")
            return {
                "response": f"Error: {str(e)}",
                "function_calls": [],
                "token_usage": {},
                "error": str(e)
            }

    def _has_content(self, response) -> bool:
        """Check if response has any content (text or function calls)."""
        if not response.candidates:
            return False
        content = response.candidates[0].content
        if not content or not content.parts:
            return False
        # Check for any meaningful content
        for part in content.parts:
            if part.text or part.function_call:
                return True
        return False

    def _has_function_calls(self, response) -> bool:
        """Check if response contains function calls."""
        if not response.candidates:
            return False
        content = response.candidates[0].content
        if not content or not content.parts:
            return False
        return any(part.function_call for part in content.parts)

    def _extract_function_calls(self, response) -> List[Dict[str, Any]]:
        """Extract function calls from response."""
        calls = []
        content = response.candidates[0].content
        for part in content.parts:
            if part.function_call:
                calls.append({
                    "name": part.function_call.name,
                    "args": dict(part.function_call.args) if part.function_call.args else {}
                })
        return calls

    def _extract_text(self, response) -> str:
        """Extract text from response."""
        if not response.candidates:
            return "No response generated."

        content = response.candidates[0].content
        if not content or not content.parts:
            return "Empty response."

        text_parts = [part.text for part in content.parts if part.text]
        return "".join(text_parts) if text_parts else "No text response."

    async def _execute_tools(
        self,
        task_id: str,
        function_calls: List[Dict[str, Any]]
    ) -> List[Dict[str, Any]]:
        """
        Execute tools via proxy to Revit client.

        Args:
            task_id: Task ID for tracking
            function_calls: List of {'name': str, 'args': dict}

        Returns:
            List of structured results with:
            - name: function name
            - args: original arguments
            - success: True if executed successfully, False if error/timeout
            - result: the result string (or error message)
            - error: error message if success=False (optional)
        """
        proxy = get_tool_proxy_manager()
        results = []

        for fc in function_calls:
            func_name = fc["name"]
            args = fc["args"]

            logger.info(f"Executing tool: {func_name} with args: {args}")

            # Queue the call and wait for client to execute
            call_id = await proxy.queue_tool_call(
                task_id=task_id,
                function_name=func_name,
                arguments=args
            )

            try:
                result = await proxy.wait_for_result(
                    call_id,
                    timeout=self.TOOL_TIMEOUT_SECONDS
                )

                # Check if result indicates an error (client-side errors)
                is_error = (
                    isinstance(result, str) and
                    (result.startswith("ERROR:") or result.startswith("Error:") or
                     "exception" in result.lower() or "failed" in result.lower()[:50])
                )

                if is_error:
                    logger.warning(f"Tool {func_name} returned error: {result[:100]}")
                    results.append({
                        "name": func_name,
                        "args": args,
                        "success": False,
                        "result": result,
                        "error": result
                    })
                else:
                    logger.info(f"Tool {func_name} completed successfully")
                    results.append({
                        "name": func_name,
                        "args": args,
                        "success": True,
                        "result": result
                    })
            except TimeoutError:
                error_msg = f"Revit client did not respond in {self.TOOL_TIMEOUT_SECONDS}s - check plugin is active"
                logger.warning(f"Tool {func_name} timed out")
                results.append({
                    "name": func_name,
                    "args": args,
                    "success": False,
                    "result": error_msg,
                    "error": error_msg
                })
            except RuntimeError as e:
                error_msg = str(e)
                logger.error(f"Tool {func_name} failed: {error_msg}")
                results.append({
                    "name": func_name,
                    "args": args,
                    "success": False,
                    "result": error_msg,
                    "error": error_msg
                })

        return results

    def delete_session(self, session_id: str) -> None:
        """Delete all chats for a session."""
        keys_to_delete = [k for k in self._chats if k.startswith(f"{session_id}:")]
        for key in keys_to_delete:
            del self._chats[key]
        logger.info(f"Deleted {len(keys_to_delete)} chats for session {session_id}")


# Global LLM instance
_structor_llm: Optional[StructorLLM] = None


def get_structor_llm() -> StructorLLM:
    """Get or create the global StructorLLM instance."""
    global _structor_llm
    if _structor_llm is None:
        _structor_llm = StructorLLM()
    return _structor_llm
