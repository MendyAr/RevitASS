"""
Gemini API client with function calling support
"""
import base64
import google.generativeai as genai
import google.ai.generativelanguage as glm
from typing import List, Dict, Any, Optional
from config import settings
from tools.query_tools import QUERY_TOOLS
from tools.command_tools import COMMAND_TOOLS


class GeminiClient:
    """Handles Gemini API communication with function calling"""

    def __init__(self, system_prompt: str = None):
        """
        Initialize Gemini client with optional system prompt.

        Args:
            system_prompt: The system instruction for the model.
                          Passed once to GenerativeModel, NOT in chat history!
                          This saves tokens on every message.
        """
        genai.configure(api_key=settings.GEMINI_API_KEY)

        # Build function declarations using protos
        all_tools = QUERY_TOOLS + COMMAND_TOOLS
        tools = self._build_tools(all_tools)

        # Create the model with tools AND system_instruction
        # system_instruction is NOT part of conversation history - saves tokens!
        self.model = genai.GenerativeModel(
            model_name=settings.GEMINI_MODEL,
            tools=tools,
            system_instruction=system_prompt  # Native Gemini feature - not in history!
        )
        self.conversation = None

    def _build_tools(self, tool_definitions: List[Dict]) -> List:
        """Build Gemini tools from our tool definitions"""
        function_declarations = []

        for tool in tool_definitions:
            # Build parameter properties
            properties = {}
            for prop_name, prop_schema in tool["parameters"]["properties"].items():
                prop_type = self._get_type(prop_schema.get("type", "string"))
                properties[prop_name] = glm.Schema(
                    type=prop_type,
                    description=prop_schema.get("description", "")
                )

            # Create function declaration
            func_decl = glm.FunctionDeclaration(
                name=tool["name"],
                description=tool["description"],
                parameters=glm.Schema(
                    type=glm.Type.OBJECT,
                    properties=properties,
                    required=tool["parameters"].get("required", [])
                )
            )
            function_declarations.append(func_decl)

        # Return as a Tool
        return [glm.Tool(function_declarations=function_declarations)]

    def _get_type(self, type_str: str) -> glm.Type:
        """Convert JSON schema type to Gemini Type"""
        type_mapping = {
            "string": glm.Type.STRING,
            "number": glm.Type.NUMBER,
            "integer": glm.Type.INTEGER,
            "boolean": glm.Type.BOOLEAN,
            "object": glm.Type.OBJECT,
            "array": glm.Type.ARRAY
        }
        return type_mapping.get(type_str.lower(), glm.Type.STRING)

    def start_conversation(self):
        """
        Start a new conversation.

        Note: System prompt is already set in GenerativeModel via system_instruction.
        No need to pass it here - this keeps the chat history clean and saves tokens!
        """
        self.conversation = self.model.start_chat(history=[])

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
        if not self.conversation:
            return {"type": "error", "error": "Conversation not started"}

        try:
            response = self.conversation.send_message(user_message)

            # Check if response contains function call
            for part in response.parts:
                if fn_call := part.function_call:
                    return {
                        "type": "function_call",
                        "function_name": fn_call.name,
                        "function_args": dict(fn_call.args)
                    }

            # Regular text response - extract from parts
            text_parts = []
            for part in response.parts:
                if hasattr(part, 'text') and part.text:
                    text_parts.append(part.text)

            if text_parts:
                return {
                    "type": "text",
                    "content": "".join(text_parts)
                }
            else:
                return {
                    "type": "error",
                    "error": "No text content in response"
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
        if not self.conversation:
            return {"type": "error", "error": "Conversation not started"}

        try:
            # Decode base64 to bytes for Gemini API
            image_bytes = base64.b64decode(image_base64)

            # Create content parts with image using glm.Part with inline_data
            parts = []

            # Add image as inline_data using the proper format
            image_part = glm.Part(
                inline_data=glm.Blob(
                    mime_type="image/png",
                    data=image_bytes
                )
            )
            parts.append(image_part)

            # Add text message if provided
            if user_message:
                parts.append(glm.Part(text=user_message))

            # Create content and send
            content = glm.Content(parts=parts)
            response = self.conversation.send_message(content)

            # Check if response contains function call
            for part in response.parts:
                if fn_call := part.function_call:
                    return {
                        "type": "function_call",
                        "function_name": fn_call.name,
                        "function_args": dict(fn_call.args)
                    }

            # Regular text response - extract from parts
            text_parts = []
            for part in response.parts:
                if hasattr(part, 'text') and part.text:
                    text_parts.append(part.text)

            if text_parts:
                return {
                    "type": "text",
                    "content": "".join(text_parts)
                }
            else:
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
        if not self.conversation:
            return {"type": "error", "error": "Conversation not started"}

        try:
            # Create function response using protos
            response = self.conversation.send_message(
                glm.Content(
                    parts=[
                        glm.Part(
                            function_response=glm.FunctionResponse(
                                name=function_name,
                                response={"result": function_result}
                            )
                        )
                    ]
                )
            )

            # Check if Gemini wants to call another function (chained function calls)
            for part in response.parts:
                if fn_call := part.function_call:
                    return {
                        "type": "function_call",
                        "function_name": fn_call.name,
                        "function_args": dict(fn_call.args)
                    }

            # Extract text from parts safely
            text_parts = []
            for part in response.parts:
                if hasattr(part, 'text') and part.text:
                    text_parts.append(part.text)

            if text_parts:
                return {
                    "type": "text",
                    "content": "".join(text_parts)
                }
            else:
                # No text and no function call - return a default message
                return {
                    "type": "text",
                    "content": "הפעולה הושלמה בהצלחה."
                }

        except Exception as e:
            return {
                "type": "error",
                "error": str(e)
            }
