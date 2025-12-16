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

        #endregion

        #region Events

        public event EventHandler Connected;
        public event EventHandler Disconnected;
        public event EventHandler<Exception> Error;

        #endregion

        #region Properties

        public bool IsConnected => !string.IsNullOrEmpty(_sessionId);
        public string SessionId => _sessionId;

        #endregion

        #region Constructor

        public CloudApiClient(string baseUrl, string apiKey)
        {
            _baseUrl = baseUrl.TrimEnd('/');
            _httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromMinutes(5) // Long timeout for AI responses
            };
            _httpClient.DefaultRequestHeaders.Add("X-API-Key", apiKey);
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

        #region HTTP Helpers

        private async Task<JObject> PostAsync(
            string endpoint,
            object data,
            CancellationToken cancellationToken = default)
        {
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
                throw new HttpRequestException($"API Error ({response.StatusCode}): {detail}");
            }

            return JObject.Parse(responseJson);
        }

        private async Task DeleteAsync(string endpoint)
        {
            var response = await _httpClient.DeleteAsync(_baseUrl + "/api/v1" + endpoint);
            response.EnsureSuccessStatusCode();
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
}
