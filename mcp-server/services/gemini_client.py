"""
Gemini API client with function calling support
Using the NEW google-genai SDK (not google.generativeai)
Based on: docs/GeminiGuide/FunctionCalling.md and docs/GeminiGuide/Gemini3.md
"""
import os
import base64
from typing import List, Dict, Any, Optional
from google import genai
from google.genai import types

# Use relative imports when running as part of the package
try:
    from core.config import settings
    from tools.queries import QUERY_TOOLS
    from tools.commands import COMMAND_TOOLS
except ImportError:
    # Fallback for direct execution
    import sys
    sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    from core.config import settings
    from tools.queries import QUERY_TOOLS
    from tools.commands import COMMAND_TOOLS


class GeminiClient:
    """Handles Gemini API communication with function calling"""

    def __init__(self, system_prompt: str = None):
        """
        Initialize Gemini client with optional system prompt.

        Args:
            system_prompt: The system instruction for the model.
        """
        # Set API key in environment for the client
        os.environ["GOOGLE_API_KEY"] = settings.GEMINI_API_KEY

        # Create the client
        self.client = genai.Client()

        # Store model name and system prompt
        self.model_name = settings.GEMINI_MODEL
        self.system_prompt = system_prompt

        # Build function declarations
        all_tools = QUERY_TOOLS + COMMAND_TOOLS
        self.tools = self._build_tools(all_tools)

        # Conversation history
        self.history: List[types.Content] = []

    def _build_tools(self, tool_definitions: List[Dict]) -> List[types.Tool]:
        """Build Gemini tools from our tool definitions"""
        function_declarations = []

        for tool in tool_definitions:
            # Create function declaration dict matching the API format
            func_decl = {
                "name": tool["name"],
                "description": tool["description"],
                "parameters": tool["parameters"]
            }
            function_declarations.append(func_decl)

        # Return as Tool with function_declarations
        return [types.Tool(function_declarations=function_declarations)]

    def start_conversation(self):
        """Start a new conversation by clearing history"""
        self.history = []

        # Add system prompt as first user message if provided
        if self.system_prompt:
            # System instruction is passed via config, not in history
            pass

    def _get_config(self) -> types.GenerateContentConfig:
        """Get generation config with tools and system instruction"""
        return types.GenerateContentConfig(
            tools=self.tools,
            system_instruction=self.system_prompt
        )

    async def send_message(self, user_message: str) -> Dict[str, Any]:
        """
        Send a message and handle function calls
        Returns: {
            "type": "text" | "function_call" | "error",
            "content": str (for text),
            "function_name": str (for function_call),
            "function_args": dict (for function_call),
            "error": str (for error)
        }
        """
        try:
            # Add user message to history
            user_content = types.Content(
                role="user",
                parts=[types.Part(text=user_message)]
            )
            self.history.append(user_content)

            # Send request
            response = self.client.models.generate_content(
                model=self.model_name,
                contents=self.history,
                config=self._get_config()
            )

            # Check for function call
            if response.candidates and response.candidates[0].content:
                model_content = response.candidates[0].content

                # Add model response to history
                self.history.append(model_content)

                for part in model_content.parts:
                    if part.function_call:
                        fn_call = part.function_call
                        return {
                            "type": "function_call",
                            "function_name": fn_call.name,
                            "function_args": dict(fn_call.args) if fn_call.args else {}
                        }

                # Regular text response
                text_parts = []
                for part in model_content.parts:
                    if part.text:
                        text_parts.append(part.text)

                if text_parts:
                    return {
                        "type": "text",
                        "content": "".join(text_parts)
                    }

            return {
                "type": "error",
                "error": "No valid response from model"
            }

        except Exception as e:
            return {
                "type": "error",
                "error": str(e)
            }

    async def send_message_with_image(self, user_message: str, image_base64: str) -> Dict[str, Any]:
        """
        Send a message with an image attachment
        Returns same format as send_message
        """
        try:
            # Decode base64 to bytes
            image_bytes = base64.b64decode(image_base64)

            # Create content parts with image
            parts = []

            # Add image as inline_data
            image_part = types.Part(
                inline_data=types.Blob(
                    mime_type="image/png",
                    data=image_bytes
                )
            )
            parts.append(image_part)

            # Add text message if provided
            if user_message:
                parts.append(types.Part(text=user_message))

            # Create content and add to history
            user_content = types.Content(role="user", parts=parts)
            self.history.append(user_content)

            # Send request
            response = self.client.models.generate_content(
                model=self.model_name,
                contents=self.history,
                config=self._get_config()
            )

            # Check for function call
            if response.candidates and response.candidates[0].content:
                model_content = response.candidates[0].content
                self.history.append(model_content)

                for part in model_content.parts:
                    if part.function_call:
                        fn_call = part.function_call
                        return {
                            "type": "function_call",
                            "function_name": fn_call.name,
                            "function_args": dict(fn_call.args) if fn_call.args else {}
                        }

                # Regular text response
                text_parts = []
                for part in model_content.parts:
                    if part.text:
                        text_parts.append(part.text)

                if text_parts:
                    return {
                        "type": "text",
                        "content": "".join(text_parts)
                    }

            return {
                "type": "text",
                "content": "התמונה התקבלה ונותחה."
            }

        except Exception as e:
            return {
                "type": "error",
                "error": str(e)
            }

    async def send_function_response(self, function_name: str, function_result: str) -> Dict[str, Any]:
        """
        Send function result back to Gemini
        Returns same format as send_message - can be text, function_call, or error
        """
        try:
            # Create function response part using the correct format
            function_response_part = types.Part.from_function_response(
                name=function_name,
                response={"result": function_result}
            )

            # Add to history as user content
            user_content = types.Content(
                role="user",
                parts=[function_response_part]
            )
            self.history.append(user_content)

            # Send request
            response = self.client.models.generate_content(
                model=self.model_name,
                contents=self.history,
                config=self._get_config()
            )

            # Check for another function call (chained function calls)
            if response.candidates and response.candidates[0].content:
                model_content = response.candidates[0].content
                self.history.append(model_content)

                for part in model_content.parts:
                    if part.function_call:
                        fn_call = part.function_call
                        return {
                            "type": "function_call",
                            "function_name": fn_call.name,
                            "function_args": dict(fn_call.args) if fn_call.args else {}
                        }

                # Regular text response
                text_parts = []
                for part in model_content.parts:
                    if part.text:
                        text_parts.append(part.text)

                if text_parts:
                    return {
                        "type": "text",
                        "content": "".join(text_parts)
                    }

            return {
                "type": "text",
                "content": "הפעולה הושלמה בהצלחה."
            }

        except Exception as e:
            return {
                "type": "error",
                "error": str(e)
            }
