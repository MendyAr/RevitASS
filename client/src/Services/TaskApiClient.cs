using System;
using System.Collections.Generic;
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
    /// HTTP client for task-based API communication with ADK agent system.
    /// Supports task creation, polling, tool execution, and confirmations.
    /// </summary>
    public class TaskApiClient : IDisposable
    {
        #region Private Fields

        private readonly HttpClient _httpClient;
        private readonly string _baseUrl;
        private bool _isDisposed;
        private const int DefaultPollIntervalMs = 500;
        private const int DefaultTimeoutSeconds = 300;
        private readonly Func<Task<string>> _accessTokenProvider;

        #endregion

        #region Events

        public event EventHandler<TaskStatusEventArgs> TaskStatusChanged;
        public event EventHandler<ToolCallEventArgs> ToolCallReceived;
        public event EventHandler<ConfirmationEventArgs> ConfirmationRequired;
        public event EventHandler<TaskCompletedEventArgs> TaskCompleted;
        public event EventHandler<Exception> Error;
        /// <summary>
        /// Fired when server returns 401 (token invalid/expired/user deleted).
        /// Subscribers should clear cached tokens and prompt for re-login.
        /// </summary>
        public event EventHandler TokenInvalidated;

        #endregion

        #region Constructor

        public TaskApiClient(string baseUrl, Func<Task<string>> accessTokenProvider = null)
        {
            _baseUrl = baseUrl.TrimEnd('/');
            _httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(DefaultTimeoutSeconds)
            };
            _accessTokenProvider = accessTokenProvider;
            _httpClient.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/json"));
        }

        #endregion

        #region Task Operations

        /// <summary>
        /// Create a new task from user message.
        /// </summary>
        public async Task<TaskInfo> CreateTaskAsync(
            string sessionId,
            string message,
            string projectContext = null,
            CancellationToken cancellationToken = default)
        {
            var request = new
            {
                session_id = sessionId,
                message = message,
                project_context = projectContext
            };

            var response = await PostAsync("/tasks", request, cancellationToken);

            return new TaskInfo
            {
                TaskId = response["task_id"]?.ToString(),
                Status = response["status"]?.ToString(),
            };
        }

        /// <summary>
        /// Get current task status.
        /// </summary>
        public async Task<TaskStatusInfo> GetTaskStatusAsync(
            string taskId,
            CancellationToken cancellationToken = default)
        {
            var response = await GetAsync($"/tasks/{taskId}", cancellationToken);
            return ParseTaskStatus(response);
        }

        /// <summary>
        /// Get pending tool calls for execution.
        /// </summary>
        public async Task<List<PendingToolCall>> GetPendingCallsAsync(
            string taskId,
            CancellationToken cancellationToken = default)
        {
            var response = await GetAsync($"/tasks/{taskId}/pending-calls", cancellationToken);

            var calls = new List<PendingToolCall>();
            var pendingCalls = response["pending_calls"] as JArray;

            if (pendingCalls != null)
            {
                foreach (var call in pendingCalls)
                {
                    calls.Add(new PendingToolCall
                    {
                        Id = call["id"]?.ToString(),
                        FunctionName = call["function_name"]?.ToString(),
                        Arguments = call["arguments"] as JObject,
                        Status = call["status"]?.ToString()
                    });
                }
            }

            return calls;
        }

        /// <summary>
        /// Submit tool execution result.
        /// </summary>
        public async Task SubmitToolResultAsync(
            string taskId,
            string callId,
            string result,
            bool success = true,
            CancellationToken cancellationToken = default)
        {
            var request = new
            {
                call_id = callId,
                result = result,
                success = success
            };

            await PostAsync($"/tasks/{taskId}/tool-result", request, cancellationToken);
        }

        /// <summary>
        /// Confirm or reject a gated step.
        /// </summary>
        public async Task ConfirmStepAsync(
            string taskId,
            string stepId,
            bool confirmed,
            CancellationToken cancellationToken = default)
        {
            var request = new
            {
                step_id = stepId,
                confirmed = confirmed
            };

            await PostAsync($"/tasks/{taskId}/confirm", request, cancellationToken);
        }

        /// <summary>
        /// Cancel a running task.
        /// </summary>
        public async Task CancelTaskAsync(
            string taskId,
            CancellationToken cancellationToken = default)
        {
            await PostAsync($"/tasks/{taskId}/cancel", new { }, cancellationToken);
        }

        #endregion

        #region Task Execution Loop

        /// <summary>
        /// Process a task to completion, executing tool calls as needed.
        /// </summary>
        public async Task<TaskResult> ProcessTaskAsync(
            string taskId,
            Func<string, JObject, Task<string>> toolExecutor,
            Func<StepInfo, Task<bool>> confirmationHandler = null,
            int pollIntervalMs = DefaultPollIntervalMs,
            CancellationToken cancellationToken = default)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                // Get current status
                var status = await GetTaskStatusAsync(taskId, cancellationToken);

                // Notify status change
                TaskStatusChanged?.Invoke(this, new TaskStatusEventArgs { Status = status });

                // Check for completion
                if (status.IsCompleted)
                {
                    var result = new TaskResult
                    {
                        TaskId = taskId,
                        Success = true,
                        Result = status.Result
                    };
                    TaskCompleted?.Invoke(this, new TaskCompletedEventArgs { Result = result });
                    return result;
                }

                if (status.IsFailed)
                {
                    var result = new TaskResult
                    {
                        TaskId = taskId,
                        Success = false,
                        Error = status.Error
                    };
                    TaskCompleted?.Invoke(this, new TaskCompletedEventArgs { Result = result });
                    return result;
                }

                if (status.IsCancelled)
                {
                    return new TaskResult
                    {
                        TaskId = taskId,
                        Success = false,
                        Error = "Task was cancelled"
                    };
                }

                // Handle confirmation requests
                if (status.AwaitingConfirmation && status.PendingStep != null)
                {
                    ConfirmationRequired?.Invoke(this, new ConfirmationEventArgs { Step = status.PendingStep });

                    bool confirmed = true;
                    if (confirmationHandler != null)
                    {
                        confirmed = await confirmationHandler(status.PendingStep);
                    }

                    await ConfirmStepAsync(taskId, status.PendingStep.Id, confirmed, cancellationToken);

                    if (!confirmed)
                    {
                        return new TaskResult
                        {
                            TaskId = taskId,
                            Success = false,
                            Error = "User cancelled the operation"
                        };
                    }

                    continue;
                }

                // Poll for pending tool calls
                // Only hit /pending-calls when the server indicates there are pending tool calls.
                // This massively reduces HTTP chatter and speeds up simple prompts in Agentic mode.
                if (status.HasPendingToolCalls)
                {
                    var pendingCalls = await GetPendingCallsAsync(taskId, cancellationToken);

                    foreach (var call in pendingCalls)
                    {
                        ToolCallReceived?.Invoke(this, new ToolCallEventArgs { ToolCall = call });

                        try
                        {
                            // Execute the tool
                            var result = await toolExecutor(call.FunctionName, call.Arguments);

                            // Submit result
                            await SubmitToolResultAsync(taskId, call.Id, result, true, cancellationToken);
                        }
                        catch (Exception ex)
                        {
                            // Submit error
                            await SubmitToolResultAsync(taskId, call.Id, ex.Message, false, cancellationToken);
                            Error?.Invoke(this, ex);
                        }
                    }
                }

                // Brief pause before next poll
                await Task.Delay(pollIntervalMs, cancellationToken);
            }

            return new TaskResult
            {
                TaskId = taskId,
                Success = false,
                Error = "Task processing was cancelled"
            };
        }

        #endregion

        #region HTTP Helpers

        private async Task<JObject> GetAsync(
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

                // Handle 401 Unauthorized - token invalid or user deleted
                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                {
                    TokenInvalidated?.Invoke(this, EventArgs.Empty);
                }

                throw new HttpRequestException($"API Error ({response.StatusCode}): {detail}");
            }

            return JObject.Parse(responseJson);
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

        private TaskStatusInfo ParseTaskStatus(JObject json)
        {
            var steps = new List<StepInfo>();
            var stepsArray = json["steps"] as JArray;

            if (stepsArray != null)
            {
                foreach (var step in stepsArray)
                {
                    steps.Add(ParseStep(step));
                }
            }

            StepInfo pendingStep = null;
            if (json["pending_step"] != null && json["pending_step"].Type != JTokenType.Null)
            {
                pendingStep = ParseStep(json["pending_step"]);
            }

            return new TaskStatusInfo
            {
                TaskId = json["id"]?.ToString(),
                SessionId = json["session_id"]?.ToString(),
                UserMessage = json["user_message"]?.ToString(),
                Status = json["status"]?.ToString(),
                HasPendingToolCalls = json["has_pending_tool_calls"]?.ToObject<bool>() ?? false,
                PlanSummary = json["plan_summary"]?.ToString(),
                Result = json["result"]?.ToString(),
                Error = json["error"]?.ToString(),
                Steps = steps,
                AwaitingConfirmation = json["awaiting_confirmation"]?.ToObject<bool>() ?? false,
                PendingStep = pendingStep
            };
        }

        private StepInfo ParseStep(JToken step)
        {
            return new StepInfo
            {
                Id = step["id"]?.ToString(),
                Index = step["index"]?.ToObject<int>() ?? 0,
                AgentName = step["agent_name"]?.ToString(),
                Status = step["status"]?.ToString(),
                RequiresConfirmation = step["requires_confirmation"]?.ToObject<bool>() ?? false,
                Confirmed = step["confirmed"]?.ToObject<bool?>(),
                ToolName = step["tool_name"]?.ToString(),
                Error = step["error"]?.ToString()
            };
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

    #region Data Classes

    /// <summary>
    /// Basic task info returned from creation.
    /// </summary>
    public class TaskInfo
    {
        public string TaskId { get; set; }
        public string Status { get; set; }
    }

    /// <summary>
    /// Full task status with steps.
    /// </summary>
    public class TaskStatusInfo
    {
        public string TaskId { get; set; }
        public string SessionId { get; set; }
        public string UserMessage { get; set; }
        public string Status { get; set; }
        public bool HasPendingToolCalls { get; set; }
        public string PlanSummary { get; set; }
        public string Result { get; set; }
        public string Error { get; set; }
        public List<StepInfo> Steps { get; set; } = new List<StepInfo>();
        public bool AwaitingConfirmation { get; set; }
        public StepInfo PendingStep { get; set; }

        public bool IsCompleted => Status == "completed";
        public bool IsFailed => Status == "failed";
        public bool IsCancelled => Status == "cancelled";
        public bool IsRunning => Status == "executing" || Status == "planning";
    }

    /// <summary>
    /// Information about a task step.
    /// </summary>
    public class StepInfo
    {
        public string Id { get; set; }
        public int Index { get; set; }
        public string AgentName { get; set; }
        public string Status { get; set; }
        public bool RequiresConfirmation { get; set; }
        public bool? Confirmed { get; set; }
        public string ToolName { get; set; }
        public string Error { get; set; }

        public bool IsPending => Status == "pending";
        public bool IsRunning => Status == "running";
        public bool IsCompleted => Status == "completed";
        public bool IsFailed => Status == "failed";
        public bool IsAwaitingConfirmation => Status == "awaiting_confirmation";
    }

    /// <summary>
    /// Pending tool call for execution.
    /// </summary>
    public class PendingToolCall
    {
        public string Id { get; set; }
        public string FunctionName { get; set; }
        public JObject Arguments { get; set; }
        public string Status { get; set; }
    }

    /// <summary>
    /// Result of task processing.
    /// </summary>
    public class TaskResult
    {
        public string TaskId { get; set; }
        public bool Success { get; set; }
        public string Result { get; set; }
        public string Error { get; set; }
    }

    #endregion

    #region Event Args

    public class TaskStatusEventArgs : EventArgs
    {
        public TaskStatusInfo Status { get; set; }
    }

    public class ToolCallEventArgs : EventArgs
    {
        public PendingToolCall ToolCall { get; set; }
    }

    public class ConfirmationEventArgs : EventArgs
    {
        public StepInfo Step { get; set; }
    }

    public class TaskCompletedEventArgs : EventArgs
    {
        public TaskResult Result { get; set; }
    }

    #endregion
}
