using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Structor.Services
{
    /// <summary>
    /// HTTP client for cloud API communication - replaces WebSocketClient.
    /// Communicates with FastAPI server via REST endpoints.
    /// </summary>
    public class CloudApiClient : IDisposable
    {
        #region Private Fields

        private readonly HttpClient _httpClient;
        private readonly string _baseUrl;
        private string _sessionId;
        private string _currentRequestId;
        private bool _isDisposed;
        private readonly Func<Task<string>> _accessTokenProvider;

        #endregion

        #region Events

        public event EventHandler Connected;
        public event EventHandler Disconnected;
        public event EventHandler<Exception> Error;
        /// <summary>
        /// Fired when server returns 401 (token invalid/expired/user deleted).
        /// Subscribers should clear cached tokens and prompt for re-login.
        /// </summary>
        public event EventHandler TokenInvalidated;

        #endregion

        #region Properties

        public bool IsConnected => !string.IsNullOrEmpty(_sessionId);
        public string SessionId => _sessionId;

        #endregion

        #region Constructor

        public CloudApiClient(string baseUrl, Func<Task<string>> accessTokenProvider = null)
        {
            _baseUrl = baseUrl.TrimEnd('/');
            _httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromMinutes(5) // Long timeout for AI responses
            };
            _accessTokenProvider = accessTokenProvider;
            _httpClient.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/json"));
        }

        #endregion

        #region Session Management

        /// <summary>
        /// Create a new session with project context
        /// </summary>
        public async Task<bool> CreateSessionAsync(string projectContext, string language = "he")
        {
            try
            {
                var request = new
                {
                    project_context = projectContext,
                    preferred_language = language
                };

                var response = await PostAsync("/sessions", request);

                if (response["session_id"] != null)
                {
                    _sessionId = response["session_id"].ToString();
                    Connected?.Invoke(this, EventArgs.Empty);
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                Error?.Invoke(this, ex);
                return false;
            }
        }

        /// <summary>
        /// Link Revit/Autodesk account to Firebase user for license validation
        /// </summary>
        public async Task LinkRevitAccountAsync(string autodeskId, string autodeskUsername = null)
        {
            var request = new
            {
                autodesk_id = autodeskId,
                autodesk_username = autodeskUsername
            };

            await PostAsync("/auth/link-revit", request);
        }

        /// <summary>
        /// Close session and disconnect
        /// </summary>
        public async Task DisconnectAsync()
        {
            if (!IsConnected) return;

            try
            {
                await DeleteAsync($"/sessions/{_sessionId}");
            }
            catch
            {
                // Ignore disconnect errors
            }
            finally
            {
                _sessionId = null;
                Disconnected?.Invoke(this, EventArgs.Empty);
            }
        }

        #endregion

        #region Chat Operations

        /// <summary>
        /// Send user message and get AI response
        /// </summary>
        public async Task<ChatResponse> SendMessageAsync(
            string message,
            string imageBase64 = null,
            CancellationToken cancellationToken = default)
        {
            EnsureSession();

            var request = new
            {
                session_id = _sessionId,
                message = message,
                image_base64 = imageBase64
            };

            var response = await PostAsync("/chat/message", request, cancellationToken);
            _currentRequestId = response["request_id"]?.ToString();

            return ParseChatResponse(response);
        }

        /// <summary>
        /// Send function execution result back to AI
        /// </summary>
        public async Task<ChatResponse> SendFunctionResponseAsync(
            string functionName,
            string result,
            CancellationToken cancellationToken = default)
        {
            EnsureSession();

            var request = new
            {
                session_id = _sessionId,
                request_id = _currentRequestId,
                function_name = functionName,
                result = result
            };

            var response = await PostAsync("/chat/function-response", request, cancellationToken);
            _currentRequestId = response["request_id"]?.ToString();

            return ParseChatResponse(response);
        }

        /// <summary>
        /// Send multiple function execution results back to AI together.
        /// Per Gemini docs for parallel function calling:
        /// All function responses must be grouped together in one message.
        /// </summary>
        public async Task<ChatResponse> SendMultipleFunctionResponsesAsync(
            System.Collections.Generic.List<FunctionResponseItem> functionResponses,
            CancellationToken cancellationToken = default)
        {
            EnsureSession();

            var request = new
            {
                session_id = _sessionId,
                request_id = _currentRequestId,
                function_responses = functionResponses.ConvertAll(fr => new
                {
                    function_name = fr.FunctionName,
                    result = fr.Result
                })
            };

            var response = await PostAsync("/chat/function-responses", request, cancellationToken);
            _currentRequestId = response["request_id"]?.ToString();

            return ParseChatResponse(response);
        }

        /// <summary>
        /// Cancel current request
        /// </summary>
        public async Task CancelAsync()
        {
            if (string.IsNullOrEmpty(_currentRequestId)) return;

            try
            {
                var request = new
                {
                    session_id = _sessionId,
                    request_id = _currentRequestId
                };
                await PostAsync("/chat/cancel", request);
            }
            catch
            {
                // Ignore cancel errors
            }
        }

        #endregion

        #region Conversations API

        /// <summary>
        /// Get list of user's conversations for chat history sidebar
        /// </summary>
        public async Task<System.Collections.Generic.List<ConversationSummary>> GetConversationsAsync(
            int limit = 50,
            CancellationToken cancellationToken = default)
        {
            var response = await GetAsync($"/conversations?limit={limit}", cancellationToken);
            var conversations = new System.Collections.Generic.List<ConversationSummary>();

            if (response is JArray array)
            {
                foreach (var item in array)
                {
                    conversations.Add(new ConversationSummary
                    {
                        Id = item["id"]?.ToString(),
                        Title = item["title"]?.ToString(),
                        CreatedAt = item["created_at"]?.ToObject<DateTime>() ?? DateTime.MinValue,
                        UpdatedAt = item["updated_at"]?.ToObject<DateTime>() ?? DateTime.MinValue
                    });
                }
            }

            return conversations;
        }

        /// <summary>
        /// Get full conversation with message history
        /// </summary>
        public async Task<ConversationDetail> GetConversationAsync(
            string conversationId,
            int messageLimit = 100,
            CancellationToken cancellationToken = default)
        {
            var response = await GetAsync($"/conversations/{conversationId}?message_limit={messageLimit}", cancellationToken);

            var messages = new System.Collections.Generic.List<MessageInfo>();
            var messagesArray = response["messages"] as JArray;
            if (messagesArray != null)
            {
                foreach (var msg in messagesArray)
                {
                    messages.Add(new MessageInfo
                    {
                        Role = msg["role"]?.ToString(),
                        Content = msg["content"]?.ToString(),
                        CreatedAt = msg["created_at"]?.ToObject<DateTime>() ?? DateTime.MinValue
                    });
                }
            }

            return new ConversationDetail
            {
                Id = response["id"]?.ToString(),
                Title = response["title"]?.ToString(),
                CreatedAt = response["created_at"]?.ToObject<DateTime>() ?? DateTime.MinValue,
                UpdatedAt = response["updated_at"]?.ToObject<DateTime>() ?? DateTime.MinValue,
                Messages = messages
            };
        }

        /// <summary>
        /// Resume an existing conversation by creating a new session linked to it
        /// </summary>
        public async Task<bool> ResumeConversationAsync(
            string conversationId,
            string projectContext = null,
            string language = "en",
            CancellationToken cancellationToken = default)
        {
            try
            {
                var request = new
                {
                    project_context = projectContext,
                    preferred_language = language
                };

                var response = await PostAsync($"/conversations/{conversationId}/resume", request, cancellationToken);

                if (response["session_id"] != null)
                {
                    _sessionId = response["session_id"].ToString();
                    Connected?.Invoke(this, EventArgs.Empty);
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                Error?.Invoke(this, ex);
                return false;
            }
        }

        /// <summary>
        /// Update conversation title
        /// </summary>
        public async Task<bool> UpdateConversationTitleAsync(
            string conversationId,
            string newTitle,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var request = new { title = newTitle };
                await PatchAsync($"/conversations/{conversationId}", request, cancellationToken);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Delete a conversation and all its messages
        /// </summary>
        public async Task<bool> DeleteConversationAsync(
            string conversationId,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await DeleteAsync($"/conversations/{conversationId}");
                return true;
            }
            catch
            {
                return false;
            }
        }

        #endregion

        #region Feedback API

        /// <summary>
        /// Submit feedback on an AI response
        /// </summary>
        public async Task<FeedbackResponse> SubmitFeedbackAsync(
            string conversationId,
            string messageContent,
            bool isPositive,
            System.Collections.Generic.List<ContextMessage> contextMessages,
            string comment = null,
            CancellationToken cancellationToken = default)
        {
            var request = new
            {
                conversation_id = conversationId,
                message_content = messageContent,
                rating = isPositive ? "positive" : "negative",
                comment = comment,
                context_messages = contextMessages
            };

            var response = await PostAsync("/feedback", request, cancellationToken);

            return new FeedbackResponse
            {
                Id = response["id"]?.ToString(),
                CreatedAt = response["created_at"]?.ToObject<DateTime>() ?? DateTime.UtcNow
            };
        }

        #endregion

        #region HTTP Helpers

        private async Task<JToken> GetAsync(
            string endpoint,
            CancellationToken cancellationToken = default)
        {
            await EnsureAuthorizationHeaderAsync();
            var response = await _httpClient.GetAsync(
                _baseUrl + "/api/v1" + endpoint,
                cancellationToken);

            var responseJson = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                var errorObj = JObject.Parse(responseJson);
                var detail = errorObj["detail"]?.ToString() ?? response.ReasonPhrase;
                throw new HttpRequestException($"API Error ({response.StatusCode}): {detail}");
            }

            return JToken.Parse(responseJson);
        }

        private async Task<JObject> PostAsync(
            string endpoint,
            object data,
            CancellationToken cancellationToken = default)
        {
            await EnsureAuthorizationHeaderAsync();
            var json = JsonConvert.SerializeObject(data, new JsonSerializerSettings
            {
                NullValueHandling = NullValueHandling.Ignore
            });
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync(
                _baseUrl + "/api/v1" + endpoint,
                content,
                cancellationToken);

            var responseJson = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                var errorObj = JObject.Parse(responseJson);
                var detail = errorObj["detail"]?.ToString() ?? response.ReasonPhrase;

                // Handle 401 Unauthorized - token invalid or user deleted
                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                {
                    TokenInvalidated?.Invoke(this, EventArgs.Empty);
                }

                throw new HttpRequestException($"API Error ({response.StatusCode}): {detail}");
            }

            return JObject.Parse(responseJson);
        }

        private async Task DeleteAsync(string endpoint)
        {
            await EnsureAuthorizationHeaderAsync();
            var response = await _httpClient.DeleteAsync(_baseUrl + "/api/v1" + endpoint);
            response.EnsureSuccessStatusCode();
        }

        private async Task<JObject> PatchAsync(
            string endpoint,
            object data,
            CancellationToken cancellationToken = default)
        {
            await EnsureAuthorizationHeaderAsync();
            var json = JsonConvert.SerializeObject(data, new JsonSerializerSettings
            {
                NullValueHandling = NullValueHandling.Ignore
            });
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var request = new HttpRequestMessage(new HttpMethod("PATCH"), _baseUrl + "/api/v1" + endpoint)
            {
                Content = content
            };

            var response = await _httpClient.SendAsync(request, cancellationToken);
            var responseJson = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                var errorObj = JObject.Parse(responseJson);
                var detail = errorObj["detail"]?.ToString() ?? response.ReasonPhrase;
                throw new HttpRequestException($"API Error ({response.StatusCode}): {detail}");
            }

            return JObject.Parse(responseJson);
        }

        private async Task EnsureAuthorizationHeaderAsync()
        {
            if (_accessTokenProvider == null)
                return;

            var token = await _accessTokenProvider();
            if (string.IsNullOrWhiteSpace(token))
            {
                _httpClient.DefaultRequestHeaders.Authorization = null;
                return;
            }

            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", token);
        }

        #endregion

        #region Response Parsing

        private ChatResponse ParseChatResponse(JObject json)
        {
            var type = json["type"]?.ToString();
            return new ChatResponse
            {
                Type = type,
                RequestId = json["request_id"]?.ToString(),
                Content = json["content"]?.ToString(),
                FunctionName = json["function_name"]?.ToString(),
                FunctionArgs = json["function_args"] as JObject,
                FunctionCalls = json["function_calls"] as JArray,
                Error = json["error"]?.ToString()
            };
        }

        #endregion

        #region Validation

        private void EnsureSession()
        {
            if (!IsConnected)
                throw new InvalidOperationException("No active session. Call CreateSessionAsync first.");
        }

        #endregion

        #region IDisposable

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            _httpClient?.Dispose();
        }

        #endregion
    }

    /// <summary>
    /// Response from chat endpoints
    /// </summary>
    public class ChatResponse
    {
        public string Type { get; set; }
        public string RequestId { get; set; }
        public string Content { get; set; }
        public string FunctionName { get; set; }
        public JObject FunctionArgs { get; set; }
        public JArray FunctionCalls { get; set; }
        public string Error { get; set; }

        public bool IsText => Type == "text";
        public bool IsFunctionCall => Type == "function_call";
        public bool IsFunctionCalls => Type == "function_calls";
        public bool IsError => Type == "error";
        public bool IsCancelled => Type == "cancelled";
    }

    /// <summary>
    /// Individual function call info for parallel execution
    /// </summary>
    public class FunctionCallInfo
    {
        public string FunctionName { get; set; }
        public JObject FunctionArgs { get; set; }
    }

    /// <summary>
    /// Function response item for batch responses
    /// </summary>
    public class FunctionResponseItem
    {
        public string FunctionName { get; set; }
        public string Result { get; set; }
    }

    /// <summary>
    /// Summary of a conversation for chat history list
    /// </summary>
    public class ConversationSummary
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    /// <summary>
    /// Full conversation with message history
    /// </summary>
    public class ConversationDetail
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public System.Collections.Generic.List<MessageInfo> Messages { get; set; }
    }

    /// <summary>
    /// Information about a message in a conversation
    /// </summary>
    public class MessageInfo
    {
        public string Role { get; set; }
        public string Content { get; set; }
        public DateTime CreatedAt { get; set; }

        public bool IsUser => Role == "user";
        public bool IsAssistant => Role == "assistant";
        public bool IsSystem => Role == "system";
    }

    /// <summary>
    /// Context message for feedback submission
    /// </summary>
    public class ContextMessage
    {
        [JsonProperty("role")]
        public string Role { get; set; }

        [JsonProperty("content")]
        public string Content { get; set; }
    }

    /// <summary>
    /// Response from feedback submission
    /// </summary>
    public class FeedbackResponse
    {
        public string Id { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
