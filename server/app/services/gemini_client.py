"""
Gemini API client with function calling support
Using the NEW google-genai SDK (not google.generativeai)

Key insight from Gemini docs:
- The SDK Chat API (client.chats.create) handles thought signatures automatically
- For gemini-2.5-flash, signatures are optional but Chat API handles them anyway
- Use chat.send_message() for both user messages AND function responses
"""
import os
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
        """Initialize Gemini client"""
        os.environ["GOOGLE_API_KEY"] = settings.GEMINI_API_KEY
        self.client = genai.Client()
        self.model_name = settings.GEMINI_MODEL.strip()  # Remove any trailing whitespace

        logger.info(f"Initializing GeminiClient with model: {self.model_name}")

        # Build function declarations from tools
        all_tools = QUERY_TOOLS + COMMAND_TOOLS
        self.tools = self._build_tools(all_tools)

        # Store Chat objects per session - Chat API handles history internally
        self._chats: Dict[str, Any] = {}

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
        """Get generation config with tools and system instruction"""
        return types.GenerateContentConfig(
            tools=self.tools,
            system_instruction=system_prompt,
            # Disable automatic function calling - C# client handles execution
            automatic_function_calling=types.AutomaticFunctionCallingConfig(disable=True)
        )

    def get_or_create_chat(self, session_id: str, system_prompt: str) -> Any:
        """Get existing chat or create new one for session

        The Chat API manages conversation history and thought signatures internally.
        """
        if session_id not in self._chats:
            config = self._get_config(system_prompt)
            self._chats[session_id] = self.client.chats.create(
                model=self.model_name,
                config=config
            )
            logger.info(f"Created new Chat for session {session_id} with model {self.model_name}")
        return self._chats[session_id]

    def delete_session(self, session_id: str):
        """Delete chat session"""
        if session_id in self._chats:
            del self._chats[session_id]
            logger.info(f"Deleted Chat for session {session_id}")

    def _process_response(self, response) -> Dict[str, Any]:
        """Process Gemini response into standardized format"""
        if response.candidates and response.candidates[0].content:
            model_content = response.candidates[0].content

            # CRITICAL: Check if parts is not None before iterating
            if model_content.parts:
                # Check for function calls
                for part in model_content.parts:
                    if part.function_call:
                        fn_call = part.function_call
                        return {
                            "type": "function_call",
                            "function_name": fn_call.name,
                            "function_args": dict(fn_call.args) if fn_call.args else {}
                        }

                # Regular text response
                text_parts = [part.text for part in model_content.parts if part.text]
                if text_parts:
                    return {
                        "type": "text",
                        "content": "".join(text_parts)
                    }

        return {
            "type": "error",
            "error": "No valid response from model"
        }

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
