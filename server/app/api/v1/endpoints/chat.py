"""
Chat endpoints - main conversation flow

The GeminiClient uses the Chat API which manages conversation history
and thought signatures internally per session_id.
"""
from fastapi import APIRouter, Depends, HTTPException
from uuid import uuid4

from ....models.requests import ChatMessageRequest, FunctionResponseRequest, MultipleFunctionResponsesRequest, CancelRequest
from ....models.responses import ChatResponse, FunctionCallInfo
from ....core.security import verify_api_key
from ....dependencies import get_session_manager, get_gemini_client
from ....services.session_manager import SessionManager, ConversationMessage
from ....services.gemini_client import GeminiClient
from ....services.prompt_builder import build_system_prompt

router = APIRouter(prefix="/chat", tags=["chat"])


@router.post("/message", response_model=ChatResponse)
async def send_message(
    request: ChatMessageRequest,
    _: str = Depends(verify_api_key),
    session_manager: SessionManager = Depends(get_session_manager),
    gemini_client: GeminiClient = Depends(get_gemini_client)
):
    """
    Send a user message and get AI response.

    Returns either:
    - type="text": Final AI response text
    - type="function_call": AI wants to execute a function (send result to /function-response)
    - type="error": Something went wrong
    """
    # Get session
    session = session_manager.get_session(request.session_id)
    if not session:
        raise HTTPException(status_code=404, detail="Session not found")

    # Generate request ID and set as pending
    request_id = str(uuid4())
    session_manager.set_pending_request(request.session_id, request_id)

    # Build system prompt
    system_prompt = build_system_prompt(
        session.project_context,
        session.preferred_language
    )

    # Add user message to conversation history
    session_manager.add_message(request.session_id, ConversationMessage(
        role="user",
        content=request.message
    ))

    # Send to Gemini (with or without image)
    # Chat API manages history internally per session_id
    if request.image_base64:
        response = await gemini_client.send_message_with_image(
            session_id=request.session_id,
            user_message=request.message,
            image_base64=request.image_base64,
            system_prompt=system_prompt
        )
    else:
        response = await gemini_client.send_message(
            session_id=request.session_id,
            user_message=request.message,
            system_prompt=system_prompt
        )

    # Check if cancelled
    if session_manager.is_cancelled(request.session_id):
        return ChatResponse(type="cancelled", request_id=request_id)

    # Handle response
    if response["type"] == "function_call":
        # Single function call - add to conversation history
        session_manager.add_message(request.session_id, ConversationMessage(
            role="assistant",
            function_name=response["function_name"],
            function_args=response["function_args"]
        ))
        return ChatResponse(
            type="function_call",
            request_id=request_id,
            function_name=response["function_name"],
            function_args=response["function_args"]
        )
    elif response["type"] == "function_calls":
        # Multiple parallel function calls - add all to conversation history
        for fc in response["function_calls"]:
            session_manager.add_message(request.session_id, ConversationMessage(
                role="assistant",
                function_name=fc["function_name"],
                function_args=fc["function_args"]
            ))
        return ChatResponse(
            type="function_calls",
            request_id=request_id,
            function_calls=[
                FunctionCallInfo(
                    function_name=fc["function_name"],
                    function_args=fc["function_args"]
                ) for fc in response["function_calls"]
            ]
        )
    elif response["type"] == "text":
        # Add to conversation history
        session_manager.add_message(request.session_id, ConversationMessage(
            role="assistant",
            content=response["content"]
        ))
        return ChatResponse(
            type="text",
            request_id=request_id,
            content=response["content"]
        )
    else:
        return ChatResponse(
            type="error",
            request_id=request_id,
            error=response.get("error", "Unknown error")
        )


@router.post("/function-response", response_model=ChatResponse)
async def send_function_response(
    request: FunctionResponseRequest,
    _: str = Depends(verify_api_key),
    session_manager: SessionManager = Depends(get_session_manager),
    gemini_client: GeminiClient = Depends(get_gemini_client)
):
    """
    Send function execution result back to AI.

    After receiving a function_call response, execute the function locally
    and send the result here. The AI will either:
    - Return final text response
    - Request another function (chained calls)
    - Return error
    """
    # Get session
    session = session_manager.get_session(request.session_id)
    if not session:
        raise HTTPException(status_code=404, detail="Session not found")

    # Check if cancelled
    if session_manager.is_cancelled(request.session_id):
        return ChatResponse(type="cancelled", request_id=request.request_id)

    # Build system prompt
    system_prompt = build_system_prompt(
        session.project_context,
        session.preferred_language
    )

    # Add function result to conversation history
    session_manager.add_message(request.session_id, ConversationMessage(
        role="function",
        function_name=request.function_name,
        function_result=request.result
    ))

    # Send function response to Gemini
    # Chat API manages history internally per session_id
    response = await gemini_client.send_function_response(
        session_id=request.session_id,
        function_name=request.function_name,
        function_result=request.result,
        system_prompt=system_prompt
    )

    # Generate new request ID for potential chained calls
    new_request_id = str(uuid4())
    session_manager.set_pending_request(request.session_id, new_request_id)

    # Check if cancelled
    if session_manager.is_cancelled(request.session_id):
        return ChatResponse(type="cancelled", request_id=new_request_id)

    # Handle response (same as send_message)
    if response["type"] == "function_call":
        session_manager.add_message(request.session_id, ConversationMessage(
            role="assistant",
            function_name=response["function_name"],
            function_args=response["function_args"]
        ))
        return ChatResponse(
            type="function_call",
            request_id=new_request_id,
            function_name=response["function_name"],
            function_args=response["function_args"]
        )
    elif response["type"] == "function_calls":
        # Multiple parallel function calls
        for fc in response["function_calls"]:
            session_manager.add_message(request.session_id, ConversationMessage(
                role="assistant",
                function_name=fc["function_name"],
                function_args=fc["function_args"]
            ))
        return ChatResponse(
            type="function_calls",
            request_id=new_request_id,
            function_calls=[
                FunctionCallInfo(
                    function_name=fc["function_name"],
                    function_args=fc["function_args"]
                ) for fc in response["function_calls"]
            ]
        )
    elif response["type"] == "text":
        session_manager.add_message(request.session_id, ConversationMessage(
            role="assistant",
            content=response["content"]
        ))
        return ChatResponse(
            type="text",
            request_id=new_request_id,
            content=response["content"]
        )
    else:
        return ChatResponse(
            type="error",
            request_id=new_request_id,
            error=response.get("error", "Unknown error")
        )


@router.post("/function-responses", response_model=ChatResponse)
async def send_multiple_function_responses(
    request: MultipleFunctionResponsesRequest,
    _: str = Depends(verify_api_key),
    session_manager: SessionManager = Depends(get_session_manager),
    gemini_client: GeminiClient = Depends(get_gemini_client)
):
    """
    Send multiple function execution results back to AI.

    Per Gemini docs for parallel function calling:
    All function responses must be grouped together in one message.

    After receiving a function_calls (plural) response, execute ALL functions
    and send ALL results here together. The AI will either:
    - Return final text response
    - Request more functions (chained calls)
    - Return error
    """
    # Get session
    session = session_manager.get_session(request.session_id)
    if not session:
        raise HTTPException(status_code=404, detail="Session not found")

    # Check if cancelled
    if session_manager.is_cancelled(request.session_id):
        return ChatResponse(type="cancelled", request_id=request.request_id)

    # Build system prompt
    system_prompt = build_system_prompt(
        session.project_context,
        session.preferred_language
    )

    # Add all function results to conversation history
    for func_resp in request.function_responses:
        session_manager.add_message(request.session_id, ConversationMessage(
            role="function",
            function_name=func_resp.function_name,
            function_result=func_resp.result
        ))

    # Send all function responses to Gemini together
    function_responses_data = [
        {"function_name": fr.function_name, "result": fr.result}
        for fr in request.function_responses
    ]

    response = await gemini_client.send_multiple_function_responses(
        session_id=request.session_id,
        function_responses=function_responses_data,
        system_prompt=system_prompt
    )

    # Generate new request ID for potential chained calls
    new_request_id = str(uuid4())
    session_manager.set_pending_request(request.session_id, new_request_id)

    # Check if cancelled
    if session_manager.is_cancelled(request.session_id):
        return ChatResponse(type="cancelled", request_id=new_request_id)

    # Handle response (same as other endpoints)
    if response["type"] == "function_call":
        session_manager.add_message(request.session_id, ConversationMessage(
            role="assistant",
            function_name=response["function_name"],
            function_args=response["function_args"]
        ))
        return ChatResponse(
            type="function_call",
            request_id=new_request_id,
            function_name=response["function_name"],
            function_args=response["function_args"]
        )
    elif response["type"] == "function_calls":
        for fc in response["function_calls"]:
            session_manager.add_message(request.session_id, ConversationMessage(
                role="assistant",
                function_name=fc["function_name"],
                function_args=fc["function_args"]
            ))
        return ChatResponse(
            type="function_calls",
            request_id=new_request_id,
            function_calls=[
                FunctionCallInfo(
                    function_name=fc["function_name"],
                    function_args=fc["function_args"]
                ) for fc in response["function_calls"]
            ]
        )
    elif response["type"] == "text":
        session_manager.add_message(request.session_id, ConversationMessage(
            role="assistant",
            content=response["content"]
        ))
        return ChatResponse(
            type="text",
            request_id=new_request_id,
            content=response["content"]
        )
    else:
        return ChatResponse(
            type="error",
            request_id=new_request_id,
            error=response.get("error", "Unknown error")
        )


@router.post("/cancel")
async def cancel_request(
    request: CancelRequest,
    _: str = Depends(verify_api_key),
    session_manager: SessionManager = Depends(get_session_manager)
):
    """
    Cancel an ongoing request.

    Sets a cancellation flag that will be checked during processing.
    """
    success = session_manager.cancel_request(request.session_id, request.request_id)
    return {"status": "cancelled" if success else "not_found"}
