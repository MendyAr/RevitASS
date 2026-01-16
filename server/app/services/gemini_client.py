"""
Gemini API client with function calling support
Using the NEW google-genai SDK (not google.generativeai)

Key insight from Gemini docs:
- The SDK Chat API (client.chats.create) handles thought signatures automatically
- For gemini-2.5-flash, signatures are optional but Chat API handles them anyway
- Use chat.send_message() for both user messages AND function responses
"""
import os
import re
import base64
import logging
from typing import List, Dict, Any
from google import genai
from google.genai import types

from ..config import settings
from ..tools import QUERY_TOOLS, COMMAND_TOOLS

logger = logging.getLogger(__name__)


class GeminiClient:
    """Handles Gemini API communication using the Chat API

    The Chat API automatically handles:
    - Conversation history
    - Thought signatures for thinking models
    - Multi-turn function calling
    """

    def __init__(self):
        """Initialize Gemini client
        
        Raises:
            RuntimeError: If Gemini API key is invalid or client initialization fails.
        """
        try:
            os.environ["GOOGLE_API_KEY"] = settings.GEMINI_API_KEY
            self.client = genai.Client()
            self.model_name = settings.GEMINI_MODEL.strip()  # Remove any trailing whitespace

            logger.info(f"Initializing GeminiClient with model: {self.model_name}")

            # Build function declarations from tools
            all_tools = QUERY_TOOLS + COMMAND_TOOLS
            self.tools = self._build_tools(all_tools)

            # Store Chat objects per session - Chat API handles history internally
            self._chats: Dict[str, Any] = {}
            
            logger.info(f"GeminiClient initialized successfully with {len(all_tools)} tools")
        except Exception as e:
            logger.error(f"Failed to initialize GeminiClient: {e}")
            raise RuntimeError(f"Gemini client initialization failed: {e}") from e

    def _build_tools(self, tool_definitions: List[Dict]) -> List[types.Tool]:
        """Build Gemini tools from our tool definitions"""
        function_declarations = []
        for tool in tool_definitions:
            func_decl = {
                "name": tool["name"],
                "description": tool["description"],
                "parameters": tool["parameters"]
            }
            function_declarations.append(func_decl)
        return [types.Tool(function_declarations=function_declarations)]

    def _get_config(self, system_prompt: str) -> types.GenerateContentConfig:
        """Get generation config with tools, system instruction, and thinking

        Thinking mode enables Gemini 2.5 to reason through complex requests
        before responding, improving multi-step planning and execution.
        """
        return types.GenerateContentConfig(
            tools=self.tools,
            system_instruction=system_prompt,
            # Disable automatic function calling - C# client handles execution
            automatic_function_calling=types.AutomaticFunctionCallingConfig(disable=True),
            # Enable thinking for complex multi-step operations
            # Dynamic budget (-1): model decides based on task complexity
            # - Simple queries → minimal thinking
            # - Complex creation (perimeter walls) → more reasoning
            thinking_config=types.ThinkingConfig(thinking_budget=-1)
        )

    def get_or_create_chat(self, session_id: str, system_prompt: str) -> Any:
        """Get existing chat or create new one for session

        The Chat API manages conversation history and thought signatures internally.
        
        Raises:
            RuntimeError: If chat creation fails (invalid model, API key, etc.)
        """
        if session_id not in self._chats:
            try:
                config = self._get_config(system_prompt)
                self._chats[session_id] = self.client.chats.create(
                    model=self.model_name,
                    config=config
                )
                logger.info(f"Created new Chat for session {session_id} with model {self.model_name}")
            except Exception as e:
                logger.error(f"Failed to create chat for session {session_id}: {e}")
                raise RuntimeError(
                    f"Failed to create Gemini chat: {e}. "
                    f"Check if model '{self.model_name}' is valid and API key has access."
                ) from e
        return self._chats[session_id]

    def delete_session(self, session_id: str):
        """Delete chat session"""
        if session_id in self._chats:
            del self._chats[session_id]
            logger.info(f"Deleted Chat for session {session_id}")

    def _filter_thought_blocks(self, text: str) -> str:
        """Remove THOUGHT blocks from response text to hide internal AI reasoning"""
        if not text:
            return text

        # Remove complete THOUGHT blocks (multi-line) - stops at double newline followed by capital or bullet
        text = re.sub(r'THOUGHT[\s\S]*?(?=\n\n[A-Z]|\n\n\*|\n\n-|\n\n\d|$)', '', text, flags=re.IGNORECASE)

        # Remove standalone THOUGHT: lines
        text = re.sub(r'^\s*THOUGHT:.*$', '', text, flags=re.MULTILINE | re.IGNORECASE)

        # Clean up extra whitespace
        text = re.sub(r'\n{3,}', '\n\n', text)

        return text.strip()

    def _process_response(self, response) -> Dict[str, Any]:
        """Process Gemini response into standardized format"""
        try:
            # Check for candidates
            if not response.candidates:
                logger.warning("Response has no candidates")
                return {"type": "error", "error": "Model returned empty response"}

            candidate = response.candidates[0]

            # Log finish reason for debugging
            if hasattr(candidate, 'finish_reason'):
                logger.info(f"Finish reason: {candidate.finish_reason}")

            if not candidate.content:
                logger.warning("Candidate has no content")
                return {"type": "error", "error": "Model returned no content"}

            model_content = candidate.content

            if not model_content.parts:
                logger.warning("Content has no parts")
                return {"type": "error", "error": "Model returned empty parts"}

            # Log all parts for debugging
            part_types = []
            for part in model_content.parts:
                if part.function_call:
                    part_types.append("function_call")
                elif part.text:
                    part_types.append("text")
                elif hasattr(part, 'thought') and part.thought:
                    part_types.append("thought")
                else:
                    part_types.append("unknown")
            logger.info(f"Response parts: {part_types}")

            # Collect ALL function calls, not just the first one
            function_calls = []
            for part in model_content.parts:
                if part.function_call:
                    fn_call = part.function_call
                    function_calls.append({
                        "function_name": fn_call.name,
                        "function_args": dict(fn_call.args) if fn_call.args else {}
                    })

            # If we have function calls, return them
            if function_calls:
                if len(function_calls) == 1:
                    # Single function call - return original format for backwards compatibility
                    return {
                        "type": "function_call",
                        "function_name": function_calls[0]["function_name"],
                        "function_args": function_calls[0]["function_args"]
                    }
                else:
                    # Multiple function calls - return new format
                    logger.info(f"Returning {len(function_calls)} parallel function calls")
                    return {
                        "type": "function_calls",
                        "function_calls": function_calls
                    }

            # Regular text response
            text_parts = [part.text for part in model_content.parts if part.text]
            if text_parts:
                content = "".join(text_parts)
                # Filter out THOUGHT blocks before returning to user
                content = self._filter_thought_blocks(content)
                if content:
                    return {
                        "type": "text",
                        "content": content
                    }

            # If only thought parts, return a helpful message
            logger.warning("Response had only thought parts, no actionable content")
            return {
                "type": "error",
                "error": "Model is still thinking. Please try again or rephrase your request."
            }

        except Exception as e:
            logger.error(f"Error processing response: {e}")
            return {"type": "error", "error": f"Error processing response: {str(e)}"}

    async def send_message(
        self,
        session_id: str,
        user_message: str,
        system_prompt: str
    ) -> Dict[str, Any]:
        """Send a user message using the Chat API

        The Chat API handles thought signatures automatically.
        """
        try:
            chat = self.get_or_create_chat(session_id, system_prompt)
            response = chat.send_message(user_message)
            return self._process_response(response)

        except Exception as e:
            logger.error(f"Error in send_message: {e}")
            return {"type": "error", "error": str(e)}

    async def send_message_with_image(
        self,
        session_id: str,
        user_message: str,
        image_base64: str,
        system_prompt: str
    ) -> Dict[str, Any]:
        """Send a message with an image attachment using Chat API"""
        try:
            chat = self.get_or_create_chat(session_id, system_prompt)

            # Decode base64 to bytes
            image_bytes = base64.b64decode(image_base64)

            # Create content parts
            parts = [
                types.Part(
                    inline_data=types.Blob(
                        mime_type="image/png",
                        data=image_bytes
                    )
                )
            ]
            if user_message:
                parts.append(types.Part.from_text(text=user_message))

            response = chat.send_message(parts)
            return self._process_response(response)

        except Exception as e:
            logger.error(f"Error in send_message_with_image: {e}")
            return {"type": "error", "error": str(e)}

    async def send_function_response(
        self,
        session_id: str,
        function_name: str,
        function_result: str,
        system_prompt: str
    ) -> Dict[str, Any]:
        """Send function result back using Chat API

        The Chat API handles thought signatures automatically.
        Just send the function response part via chat.send_message().
        """
        try:
            chat = self.get_or_create_chat(session_id, system_prompt)

            # Create function response part
            function_response_part = types.Part.from_function_response(
                name=function_name,
                response={"result": function_result}
            )

            # Send via Chat API - it handles thought signatures internally
            response = chat.send_message([function_response_part])
            return self._process_response(response)

        except Exception as e:
            logger.error(f"Error in send_function_response: {e}")
            return {"type": "error", "error": str(e)}

    async def send_multiple_function_responses(
        self,
        session_id: str,
        function_responses: List[Dict[str, str]],
        system_prompt: str
    ) -> Dict[str, Any]:
        """Send multiple function results back together using Chat API

        Per Gemini docs for parallel function calling:
        All function responses must be grouped together in one message.

        Args:
            session_id: Session identifier
            function_responses: List of {"function_name": str, "result": str}
            system_prompt: System prompt for context

        Returns:
            Processed response from Gemini
        """
        try:
            chat = self.get_or_create_chat(session_id, system_prompt)

            # Create all function response parts
            response_parts = []
            for func_resp in function_responses:
                part = types.Part.from_function_response(
                    name=func_resp["function_name"],
                    response={"result": func_resp["result"]}
                )
                response_parts.append(part)

            logger.info(f"Sending {len(response_parts)} function responses together")

            # Send all responses together via Chat API
            response = chat.send_message(response_parts)
            return self._process_response(response)

        except Exception as e:
            logger.error(f"Error in send_multiple_function_responses: {e}")
            return {"type": "error", "error": str(e)}
