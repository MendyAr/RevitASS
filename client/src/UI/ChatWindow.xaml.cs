using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Newtonsoft.Json.Linq;
using System.Threading.Tasks;
using Structor.Commands;
using Structor.Queries;
using Structor.Services;
using Structor.Services.FunctionRouting;
using Structor.UI.Components;
using Structor.Core.Configuration;

namespace Structor
{
    /// <summary>
    /// Chat window for Revit AI assistant - handles HTTP communication with cloud API,
    /// message display, image attachments, and function routing.
    /// </summary>
    public partial class ChatWindow : Window
    {
        #region Private Fields

        private readonly QueryFacade _queryFacade;
        private readonly CloudApiClient _apiClient;
        private readonly RevitCommandHandler _commandHandler;
        private readonly FunctionRouter _functionRouter;
        private readonly MessageDisplay _messageDisplay;
        private readonly ImageHandler _imageHandler;
        private readonly FirebaseAuthService _firebaseAuthService;
        private readonly FirebaseTokenStore _firebaseTokenStore;
        private readonly SemaphoreSlim _authLock = new SemaphoreSlim(1, 1);
        private string _cachedAccessToken;  // Non-blocking cache for reentrant calls
        private bool _authConfigNotified;
        private bool _connectionStarted;

        // Autodesk/Revit license info for account linking
        private readonly string _autodeskId;
        private readonly string _autodeskUsername;
        private bool _revitAccountLinked;

        private bool _isInitialized;
        private bool _isWaitingForResponse;
        private bool _isClosing;
        private CancellationTokenSource _cancellationTokenSource;
        private Storyboard _thinkingAnimation;
        
        // Task API client for ADK agent system
        private readonly TaskApiClient _taskApiClient;
        private string _currentTaskId;
        private string _pendingConfirmationStepId;
        private bool _useTaskApi; // Loaded from settings

        // Chat history sidebar
        private bool _sidebarExpanded = false;
        private string _currentConversationId;
        private System.Collections.Generic.List<ConversationSummary> _conversations;

        // Feedback feature - track messages for context
        private System.Collections.Generic.List<ContextMessage> _messageHistory = new System.Collections.Generic.List<ContextMessage>();
        private string _pendingFeedbackMessage;
        private bool _pendingFeedbackIsPositive;

        #endregion

        #region Constructor

        public ChatWindow(QueryFacade queryFacade, RevitCommandHandler commandHandler, string autodeskId = null, string autodeskUsername = null)
        {
            InitializeComponent();

            _queryFacade = queryFacade ?? throw new ArgumentNullException(nameof(queryFacade));
            _commandHandler = commandHandler ?? throw new ArgumentNullException(nameof(commandHandler));

            // Store Autodesk/Revit info for license linking
            _autodeskId = autodeskId;
            _autodeskUsername = autodeskUsername;

            // Load settings and initialize cloud API client
            var settings = SettingsManager.Settings;
            if (!string.IsNullOrWhiteSpace(settings.FirebaseApiKey))
            {
                _firebaseAuthService = new FirebaseAuthService(settings.FirebaseApiKey);
            }
            _firebaseTokenStore = new FirebaseTokenStore(settings);
            _apiClient = new CloudApiClient(settings.CloudApiUrl, GetValidAccessTokenAsync);
            
            // Initialize Task API client for ADK agent system
            _taskApiClient = new TaskApiClient(settings.CloudApiUrl, GetValidAccessTokenAsync);
            
            // Load agentic mode setting
            _useTaskApi = settings.UseAgenticMode;

            // Initialize service components
            _functionRouter = new FunctionRouter(_queryFacade, _commandHandler);
            _messageDisplay = new MessageDisplay(MessagePanel, ScrollViewer, ResolveStyle);
            _imageHandler = new ImageHandler();

            // Wire up API client events
            _apiClient.Connected += OnApiConnected;
            _apiClient.Disconnected += OnApiDisconnected;
            _apiClient.Error += OnApiError;
            _apiClient.TokenInvalidated += OnTokenInvalidated;

            // Wire up Task API client events for ADK system
            _taskApiClient.TaskStatusChanged += OnTaskStatusChanged;
            _taskApiClient.ToolCallReceived += OnToolCallReceived;
            _taskApiClient.ConfirmationRequired += OnConfirmationRequired;
            _taskApiClient.TaskCompleted += OnTaskCompleted;
            _taskApiClient.Error += OnTaskApiError;
            _taskApiClient.TokenInvalidated += OnTokenInvalidated;

            // Wire up image handler events
            _imageHandler.ImageAttachmentChanged += OnImageAttachmentChanged;

            // Wire up feedback event from MessageDisplay
            _messageDisplay.FeedbackRequested += OnFeedbackRequested;

            // Wire up UI input events
            TxtInput.TextChanged += OnInputTextChanged;
            TxtInput.GotFocus += OnInputGotFocus;
            TxtInput.LostFocus += OnInputLostFocus;

            // Initialize thinking animation
            _thinkingAnimation = (Storyboard)FindResource("ThinkingAnimation");

            // Set initial connection status
            UpdateConnectionStatus(false, "Connecting...");

            // Begin async connection after the window is shown
            Loaded += OnWindowLoaded;

            // Set focus to input
            TxtInput.Focus();
        }

        #endregion

        #region Style Resolution

        /// <summary>
        /// Resolves a style resource by name for use by MessageDisplay component
        /// </summary>
        private Style ResolveStyle(string styleName)
        {
            return (Style)FindResource(styleName);
        }

        #endregion

        #region Authentication

        private async Task<string> GetValidAccessTokenAsync()
        {
            // Fast path: return cached token if still valid (no lock needed)
            // This prevents deadlock when called reentrantly from CloudApiClient
            if (!string.IsNullOrWhiteSpace(_cachedAccessToken) &&
                !FirebaseAuthService.IsTokenExpiring(_cachedAccessToken, TimeSpan.FromMinutes(2)))
            {
                return _cachedAccessToken;
            }

            // Slow path: need to refresh or get new token (acquire lock)
            // Use TryWait with timeout to detect potential deadlock
            if (!await _authLock.WaitAsync(TimeSpan.FromSeconds(30)))
            {
                // Likely a reentrant call - return cached token even if expiring
                System.Diagnostics.Debug.WriteLine("[Structor] Auth lock timeout - returning cached token");
                return _cachedAccessToken;
            }

            try
            {
                if (_firebaseAuthService == null)
                {
                    NotifyMissingAuthSettings();
                    return null;
                }

                // Double-check: another thread may have refreshed while we waited
                var idToken = _firebaseTokenStore.GetIdToken();
                if (!FirebaseAuthService.IsTokenExpiring(idToken, TimeSpan.FromMinutes(2)))
                {
                    _cachedAccessToken = idToken;
                    return idToken;
                }

                // Token expired or expiring - try refresh
                var refreshToken = _firebaseTokenStore.GetRefreshToken();
                if (!string.IsNullOrWhiteSpace(refreshToken))
                {
                    try
                    {
                        var refreshed = await _firebaseAuthService.RefreshTokenAsync(refreshToken);
                        if (!string.IsNullOrWhiteSpace(refreshed.IdToken))
                        {
                            _firebaseTokenStore.Save(refreshed);
                            _cachedAccessToken = refreshed.IdToken;
                            return refreshed.IdToken;
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[Structor] Token refresh failed: {ex.Message}");
                    }
                }

                // Need fresh login - release lock BEFORE showing dialog to prevent UI deadlock
                _authLock.Release();
                var loginToken = await PromptForLoginAsync();

                // Re-acquire lock briefly to update cache
                await _authLock.WaitAsync();
                _cachedAccessToken = loginToken;
                return loginToken;
            }
            finally
            {
                try { _authLock.Release(); } catch { /* Already released */ }
            }
        }

        private async Task<string> PromptForLoginAsync()
        {
            string errorMessage = null;
            int maxRetries = 3;
            int retryCount = 0;

            while (retryCount < maxRetries)
            {
                var loginResult = await PromptForCredentialsAsync(errorMessage);
                if (loginResult == null)
                    return null;

                try
                {
                    // Use session from dialog (already authenticated)
                    FirebaseAuthSession session = loginResult.Session;

                    if (!string.IsNullOrWhiteSpace(session.IdToken))
                    {
                        _firebaseTokenStore.Save(session);
                        _cachedAccessToken = session.IdToken;  // Update cache immediately

                        // Link Revit account to Firebase user (if not already linked)
                        // Note: This happens AFTER we have a valid token, so no deadlock
                        if (!_revitAccountLinked && !string.IsNullOrWhiteSpace(_autodeskId))
                        {
                            try
                            {
                                await _apiClient.LinkRevitAccountAsync(_autodeskId, _autodeskUsername);
                                _revitAccountLinked = true;
                            }
                            catch (Exception linkEx)
                            {
                                // If account is already linked to another user, show error
                                if (linkEx.Message.Contains("already linked"))
                                {
                                    retryCount++;
                                    if (retryCount >= maxRetries)
                                    {
                                        _messageDisplay.AddSystemMessage("This Revit license is linked to another account. Contact support.");
                                        return null;
                                    }
                                    errorMessage = $"This Revit license is linked to another Structor account. ({maxRetries - retryCount} attempts remaining)";
                                    _firebaseTokenStore.Clear();
                                    _cachedAccessToken = null;
                                    continue;
                                }
                                // Non-critical linking errors - log but continue
                                System.Diagnostics.Debug.WriteLine($"[Structor] Revit link warning: {linkEx.Message}");
                            }
                        }

                        return session.IdToken;
                    }

                    retryCount++;
                    errorMessage = "Authentication failed. Please try again.";
                }
                catch (Exception ex)
                {
                    retryCount++;
                    errorMessage = ex.Message;
                }
            }

            _messageDisplay.AddSystemMessage("Authentication failed after multiple attempts.");
            return null;
        }

        private async Task<FirebaseLoginResult> PromptForCredentialsAsync(string errorMessage)
        {
            if (Dispatcher.CheckAccess())
                return ShowLoginDialog(errorMessage);

            var result = await Dispatcher.InvokeAsync(() => ShowLoginDialog(errorMessage));
            return result;
        }

        private FirebaseLoginResult ShowLoginDialog(string errorMessage)
        {
            var dialog = new FirebaseLoginDialog();
            if (IsVisible)
            {
                dialog.Owner = this;
                dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
            dialog.SetError(errorMessage);

            var result = dialog.ShowDialog();
            if (result == true && dialog.AuthSession != null)
            {
                return new FirebaseLoginResult(dialog.AuthSession);
            }

            return null;
        }

        private void NotifyMissingAuthSettings()
        {
            if (_authConfigNotified)
                return;

            _authConfigNotified = true;
            Dispatcher.InvokeAsync(() =>
            {
                _messageDisplay.AddSystemMessage(
                    "Firebase auth is not configured. Set FirebaseApiKey in %AppData%\\Structor\\settings.json."
                );
            });
        }

        private sealed class FirebaseLoginResult
        {
            public FirebaseLoginResult(FirebaseAuthSession session)
            {
                Session = session;
            }

            public FirebaseAuthSession Session { get; }
        }

        #endregion

        #region Connection Management

        private async void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            if (_connectionStarted)
                return;
            _connectionStarted = true;
            await InitializeConnectionAsync();
        }

        private async Task InitializeConnectionAsync()
        {
            // Use a timeout for the entire connection flow
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(90));

            try
            {
                // Get project context
                string projectContext = _queryFacade.GetProjectContext();
                var settings = SettingsManager.Settings;

                // Get auth token with timeout
                var tokenTask = GetValidAccessTokenAsync();
                var completedTask = await Task.WhenAny(tokenTask, Task.Delay(TimeSpan.FromSeconds(30), cts.Token));

                if (completedTask != tokenTask)
                {
                    UpdateConnectionStatus(false, "Timeout");
                    _messageDisplay.AddSystemMessage("Authentication timed out. Please try again.");
                    return;
                }

                var token = await tokenTask;
                if (string.IsNullOrWhiteSpace(token))
                {
                    UpdateConnectionStatus(false, "Auth required");
                    _messageDisplay.AddSystemMessage("Authentication required to connect.");
                    return;
                }

                // Create session with cloud API (longer timeout for cold starts)
                // Note: Server may need 20-30s on cold start, so we use a generous timeout
                var sessionTask = _apiClient.CreateSessionAsync(
                    projectContext,
                    settings.PreferredLanguage
                );
                var sessionCompleted = await Task.WhenAny(sessionTask, Task.Delay(TimeSpan.FromSeconds(40), cts.Token));

                if (sessionCompleted != sessionTask)
                {
                    // Session still pending - don't show error, it may complete via event
                    // Just update status to show we're still waiting
                    UpdateConnectionStatus(false, "Connecting...");
                    return;
                }

                bool connected = await sessionTask;
                if (!connected)
                {
                    UpdateConnectionStatus(false, "Offline");
                    _messageDisplay.AddSystemMessage("Failed to connect to cloud server");
                }
            }
            catch (OperationCanceledException)
            {
                UpdateConnectionStatus(false, "Timeout");
                _messageDisplay.AddSystemMessage("Connection timed out. Please try again.");
            }
            catch (Exception ex)
            {
                UpdateConnectionStatus(false, "Error");
                _messageDisplay.AddSystemMessage($"Connection error: {ex.Message}");
            }
        }

        private void UpdateConnectionStatus(bool connected, string text = null)
        {
            Dispatcher.Invoke(() =>
            {
                if (connected)
                {
                    StatusIndicator.Fill = new SolidColorBrush(Color.FromRgb(16, 185, 129)); // #10B981 Emerald
                    StatusPulse.Fill = new SolidColorBrush(Color.FromRgb(16, 185, 129));
                    StatusText.Text = text ?? "Connected";
                }
                else
                {
                    StatusIndicator.Fill = new SolidColorBrush(Color.FromRgb(239, 68, 68)); // #EF4444 Red
                    StatusPulse.Fill = new SolidColorBrush(Color.FromRgb(239, 68, 68));
                    StatusText.Text = text ?? "Disconnected";
                }
            });
        }

        #endregion

        #region API Event Handlers

        private void OnApiConnected(object sender, EventArgs e)
        {
            Dispatcher.InvokeAsync(() =>
            {
                _isInitialized = true;
                UpdateConnectionStatus(true, "Ready");

                // Show welcome panel if no messages exist
                if (MessagePanel.Children.Count == 0)
                {
                    WelcomePanel.Visibility = Visibility.Visible;
                }
            });
        }

        private void OnApiDisconnected(object sender, EventArgs e)
        {
            Dispatcher.InvokeAsync(() =>
            {
                UpdateConnectionStatus(false, "Disconnected");
                _isInitialized = false;
                HideThinkingIndicator();
            });
        }

        private void OnApiError(object sender, Exception ex)
        {
            Dispatcher.InvokeAsync(() =>
            {
                UpdateConnectionStatus(false, "Error");
                _messageDisplay.AddSystemMessage($"Connection error: {ex.Message}");
            });
        }

        /// <summary>
        /// Handle 401 Unauthorized - token invalid or user account deleted.
        /// Clears cached tokens and prompts for re-login.
        /// </summary>
        private void OnTokenInvalidated(object sender, EventArgs e)
        {
            System.Diagnostics.Debug.WriteLine("[Structor] Token invalidated - clearing cached tokens");

            // Clear all cached tokens immediately (synchronously)
            _cachedAccessToken = null;
            _firebaseTokenStore.Clear();
            _revitAccountLinked = false;
            _isInitialized = false;

            // Schedule re-login on UI thread with proper error handling
            Dispatcher.BeginInvoke(new Action(async () =>
            {
                try
                {
                    // Update UI
                    UpdateConnectionStatus(false, "Session expired");

                    // Small delay to let the error message display first
                    await Task.Delay(500);

                    // Prompt for re-login
                    System.Diagnostics.Debug.WriteLine("[Structor] Prompting for re-login...");
                    var token = await GetValidAccessTokenAsync();

                    if (!string.IsNullOrWhiteSpace(token))
                    {
                        System.Diagnostics.Debug.WriteLine("[Structor] Got new token, reconnecting...");
                        // Reconnect with new token
                        await InitializeConnectionAsync();
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine("[Structor] No token received, staying disconnected");
                        _messageDisplay.AddSystemMessage("Sign in required to continue.");
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Structor] Re-login failed: {ex.Message}");
                    _messageDisplay.AddSystemMessage($"Re-login failed: {ex.Message}");
                }
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        #endregion

        #region Task API Event Handlers

        private void OnTaskStatusChanged(object sender, TaskStatusEventArgs e)
        {
            Dispatcher.InvokeAsync(() =>
            {
                UpdateTimelinePanel(e.Status);
            });
        }

        private void OnToolCallReceived(object sender, ToolCallEventArgs e)
        {
            Dispatcher.InvokeAsync(() =>
            {
                System.Diagnostics.Debug.WriteLine($"[Structor] Tool call received: {e.ToolCall.FunctionName}");
            });
        }

        private void OnConfirmationRequired(object sender, ConfirmationEventArgs e)
        {
            Dispatcher.InvokeAsync(() =>
            {
                _pendingConfirmationStepId = e.Step.Id;
                string message = $"Confirm: {e.Step.AgentName}";
                if (!string.IsNullOrEmpty(e.Step.ToolName))
                {
                    message = $"Execute {e.Step.ToolName}?";
                }
                ConfirmationText.Text = message;
                ConfirmationPanel.Visibility = Visibility.Visible;
            });
        }

        private void OnTaskCompleted(object sender, TaskCompletedEventArgs e)
        {
            Dispatcher.InvokeAsync(() =>
            {
                HideThinkingIndicator();
                _isWaitingForResponse = false;

                if (e.Result.Success)
                {
                    if (!string.IsNullOrEmpty(e.Result.Result))
                    {
                        _messageDisplay.AddAIMessage(e.Result.Result);
                        TrackMessage("assistant", e.Result.Result);
                    }
                }
                else
                {
                    _messageDisplay.AddSystemMessage($"Task failed: {e.Result.Error}");
                }

                // Hide timeline after completion
                TimelinePanelContainer.Visibility = Visibility.Collapsed;
                _currentTaskId = null;
            });
        }

        private void OnTaskApiError(object sender, Exception ex)
        {
            Dispatcher.InvokeAsync(() =>
            {
                _messageDisplay.AddSystemMessage($"Task API error: {ex.Message}");
            });
        }

        #endregion

        #region Message Sending

        private async Task SendMessage()
        {
            string userText = TxtInput.Text.Trim();
            bool hasImage = _imageHandler.HasAttachedImage;

            // Validate input
            if (string.IsNullOrWhiteSpace(userText) && !hasImage)
                return;

            if (!_isInitialized)
            {
                _messageDisplay.AddSystemMessage("Not connected. Please wait...");
                return;
            }

            // Hide welcome panel when first message is sent
            WelcomePanel.Visibility = Visibility.Collapsed;

            var token = await GetValidAccessTokenAsync();
            if (string.IsNullOrWhiteSpace(token))
            {
                _messageDisplay.AddSystemMessage("Authentication required.");
                return;
            }

            if (_isWaitingForResponse)
                return;

            // Display user message
            if (hasImage)
            {
                _messageDisplay.AddUserMessageWithImage(userText, _imageHandler.AttachedImage);
            }
            else
            {
                _messageDisplay.AddUserMessage(userText);
            }

            // Track message for feedback context
            TrackMessage("user", userText);

            // Clear input and image
            TxtInput.Clear();
            if (hasImage)
            {
                _imageHandler.ClearAttachedImage();
            }

            // Route to Task API or legacy API based on feature flag
            if (_useTaskApi && !hasImage)
            {
                // Use new ADK Task API (images not yet supported)
                await SendMessageViaTaskApiAsync(userText);
            }
            else
            {
                // Use legacy Cloud API
                await SendMessageViaLegacyApiAsync(userText, hasImage);
            }
        }

        /// <summary>
        /// Send message via new ADK Task API with agent orchestration
        /// </summary>
        private async Task SendMessageViaTaskApiAsync(string userText)
        {
            ShowThinkingIndicator();
            _isWaitingForResponse = true;
            _cancellationTokenSource = new CancellationTokenSource();

            try
            {
                // Get project context for the task
                string projectContext = _queryFacade.GetProjectContext();

                // Create task via Task API
                var taskInfo = await _taskApiClient.CreateTaskAsync(
                    _apiClient.SessionId,
                    userText,
                    projectContext,
                    _cancellationTokenSource.Token
                );

                _currentTaskId = taskInfo.TaskId;
                System.Diagnostics.Debug.WriteLine($"[Structor] Created task: {_currentTaskId}");

                // Process task with polling loop - executes tool calls via FunctionRouter
                var result = await _taskApiClient.ProcessTaskAsync(
                    _currentTaskId,
                    async (functionName, args) =>
                    {
                        // Execute tool in Revit via FunctionRouter
                        return await _functionRouter.ExecuteAsync(functionName, args);
                    },
                    async (step) =>
                    {
                        // Show confirmation dialog and wait for user response
                        // This is handled via the ConfirmationRequired event and UI buttons
                        // Return true to auto-confirm for now (UI buttons handle real confirmations)
                        return true;
                    },
                    100, // Poll interval ms
                    _cancellationTokenSource.Token
                );

                // Result handling is done via OnTaskCompleted event
            }
            catch (OperationCanceledException)
            {
                _messageDisplay.AddSystemMessage("Request cancelled");
                if (!string.IsNullOrEmpty(_currentTaskId))
                {
                    try { await _taskApiClient.CancelTaskAsync(_currentTaskId); } catch { }
                }
            }
            catch (Exception ex)
            {
                _messageDisplay.AddSystemMessage($"Error: {ex.Message}");
            }
            finally
            {
                HideThinkingIndicator();
                _isWaitingForResponse = false;
                TxtInput.Focus();
            }
        }

        /// <summary>
        /// Send message via legacy Cloud API (original implementation)
        /// </summary>
        private async Task SendMessageViaLegacyApiAsync(string userText, bool hasImage)
        {
            ShowThinkingIndicator();
            _isWaitingForResponse = true;
            _cancellationTokenSource = new CancellationTokenSource();

            try
            {
                // Send message to cloud API
                ChatResponse response;
                if (hasImage)
                {
                    response = await _apiClient.SendMessageAsync(
                        userText,
                        _imageHandler.AttachedImageBase64,
                        _cancellationTokenSource.Token
                    );
                }
                else
                {
                    response = await _apiClient.SendMessageAsync(
                        userText,
                        null,
                        _cancellationTokenSource.Token
                    );
                }

                // Process response (may involve function call loop)
                await ProcessResponseAsync(response);
            }
            catch (OperationCanceledException)
            {
                _messageDisplay.AddSystemMessage("Request cancelled");
            }
            catch (Exception ex)
            {
                _messageDisplay.AddSystemMessage($"Error: {ex.Message}");
            }
            finally
            {
                HideThinkingIndicator();
                _isWaitingForResponse = false;
                TxtInput.Focus();
            }
        }

        /// <summary>
        /// Process AI response - handles text, function calls, and chained function calls
        /// </summary>
        private async Task ProcessResponseAsync(ChatResponse response)
        {
            while (!_cancellationTokenSource.IsCancellationRequested)
            {
                // DEBUG: Log response type for diagnosis
                System.Diagnostics.Debug.WriteLine($"[Structor] Response Type: '{response.Type}' | IsFunctionCalls: {response.IsFunctionCalls} | IsFunctionCall: {response.IsFunctionCall}");

                if (response.IsCancelled)
                {
                    return;
                }
                else if (response.IsError)
                {
                    _messageDisplay.AddSystemMessage($"Error: {response.Error}");
                    return;
                }
                else if (response.IsText)
                {
                    _messageDisplay.AddAIMessage(response.Content);
                    TrackMessage("assistant", response.Content);
                    return;
                }
                else if (response.IsFunctionCall)
                {
                    // Execute single function locally via router
                    string result = await _functionRouter.ExecuteAsync(
                        response.FunctionName,
                        response.FunctionArgs
                    );

                    // Check if cancelled during function execution
                    if (_cancellationTokenSource.IsCancellationRequested)
                        return;

                    // Send result back to AI and get next response
                    response = await _apiClient.SendFunctionResponseAsync(
                        response.FunctionName,
                        result,
                        _cancellationTokenSource.Token
                    );

                    // Loop continues to handle chained function calls
                }
                else if (response.IsFunctionCalls)
                {
                    // DEBUG: Confirm this code path is reached
                    System.Diagnostics.Debug.WriteLine($"[Structor] IsFunctionCalls handler triggered with {response.FunctionCalls?.Count ?? 0} calls");
                    _messageDisplay.AddSystemMessage($"Executing {response.FunctionCalls?.Count ?? 0} parallel function calls...");

                    // Execute MULTIPLE parallel function calls sequentially
                    // (must be sequential due to Revit's single-threaded model)
                    // Per Gemini docs: all function responses must be sent together
                    var functionResponses = new System.Collections.Generic.List<FunctionResponseItem>();

                    foreach (JObject funcCall in response.FunctionCalls)
                    {
                        if (_cancellationTokenSource.IsCancellationRequested)
                            return;

                        string functionName = funcCall["function_name"]?.ToString();
                        JObject functionArgs = funcCall["function_args"] as JObject;

                        if (string.IsNullOrEmpty(functionName))
                            continue;

                        // Execute function locally via router
                        string result = await _functionRouter.ExecuteAsync(
                            functionName,
                            functionArgs
                        );

                        // Collect function response for batch sending
                        functionResponses.Add(new FunctionResponseItem
                        {
                            FunctionName = functionName,
                            Result = result
                        });
                    }

                    // Check if cancelled during function execution
                    if (_cancellationTokenSource.IsCancellationRequested)
                        return;

                    // Send all function responses together per Gemini docs
                    response = await _apiClient.SendMultipleFunctionResponsesAsync(
                        functionResponses,
                        _cancellationTokenSource.Token
                    );

                    // Loop continues to handle chained function calls
                }
                else
                {
                    // Unknown response type
                    _messageDisplay.AddSystemMessage($"Unknown response type: {response.Type}");
                    return;
                }
            }
        }

        private async void StopResponse()
        {
            if (_isWaitingForResponse)
            {
                _cancellationTokenSource?.Cancel();
                
                // Cancel via appropriate API
                if (_useTaskApi && !string.IsNullOrEmpty(_currentTaskId))
                {
                    try { await _taskApiClient.CancelTaskAsync(_currentTaskId); } catch { }
                }
                else
                {
                    await _apiClient.CancelAsync();
                }
                
                _messageDisplay.AddSystemMessage("Response stopped");
            }
        }

        #endregion

        #region Thinking Indicator

        private void ShowThinkingIndicator()
        {
            ThinkingContainer.Visibility = Visibility.Visible;
            _thinkingAnimation?.Begin(this, true);
        }

        private void HideThinkingIndicator()
        {
            _thinkingAnimation?.Stop(this);
            ThinkingContainer.Visibility = Visibility.Collapsed;
            _isWaitingForResponse = false;
        }

        #endregion

        #region Input Event Handlers

        private void OnInputTextChanged(object sender, TextChangedEventArgs e)
        {
            PlaceholderText.Visibility = string.IsNullOrEmpty(TxtInput.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void OnInputGotFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(TxtInput.Text))
            {
                PlaceholderText.Visibility = Visibility.Collapsed;
            }
        }

        private void OnInputLostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(TxtInput.Text))
            {
                PlaceholderText.Visibility = Visibility.Visible;
            }
        }

        private async void TxtInput_KeyDown(object sender, KeyEventArgs e)
        {
            // Enter without Shift sends message
            if (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                e.Handled = true;
                await SendMessage();
            }
            // Escape stops response
            else if (e.Key == Key.Escape && _isWaitingForResponse)
            {
                e.Handled = true;
                StopResponse();
            }
        }

        private void TxtInput_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Ctrl+V pastes image from clipboard
            if (e.Key == Key.V && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                if (Clipboard.ContainsImage())
                {
                    e.Handled = true;
                    PasteImageFromClipboard();
                }
            }
        }

        #endregion

        #region Button Event Handlers

        private async void BtnSend_Click(object sender, RoutedEventArgs e)
        {
            await SendMessage();
        }

        private void BtnStop_Click(object sender, RoutedEventArgs e)
        {
            StopResponse();
        }

        private void BtnAttachImage_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Filter = "Image files (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif|All files (*.*)|*.*",
                Title = "Select an image to attach"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                try
                {
                    var bitmap = _imageHandler.LoadImageFromFile(openFileDialog.FileName);
                    _imageHandler.SetAttachedImage(bitmap);
                }
                catch (Exception ex)
                {
                    _messageDisplay.AddSystemMessage($"Failed to load image: {ex.Message}");
                }
            }
        }

        private void BtnRemoveImage_Click(object sender, RoutedEventArgs e)
        {
            _imageHandler.ClearAttachedImage();
        }

        private async void SuggestionChip_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string suggestionText)
            {
                TxtInput.Text = suggestionText;
                await SendMessage();
            }
        }

        private void BtnCollapseTimeline_Click(object sender, RoutedEventArgs e)
        {
            TimelinePanelContainer.Visibility = Visibility.Collapsed;
        }

        private async void BtnConfirmStep_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_currentTaskId) || string.IsNullOrEmpty(_pendingConfirmationStepId))
                return;

            try
            {
                await _taskApiClient.ConfirmStepAsync(_currentTaskId, _pendingConfirmationStepId, true);
                ConfirmationPanel.Visibility = Visibility.Collapsed;
                _pendingConfirmationStepId = null;
            }
            catch (Exception ex)
            {
                _messageDisplay.AddSystemMessage($"Confirmation failed: {ex.Message}");
            }
        }

        private async void BtnCancelStep_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_currentTaskId) || string.IsNullOrEmpty(_pendingConfirmationStepId))
                return;

            try
            {
                await _taskApiClient.ConfirmStepAsync(_currentTaskId, _pendingConfirmationStepId, false);
                ConfirmationPanel.Visibility = Visibility.Collapsed;
                TimelinePanelContainer.Visibility = Visibility.Collapsed;
                _pendingConfirmationStepId = null;
                _messageDisplay.AddSystemMessage("Operation cancelled by user");
            }
            catch (Exception ex)
            {
                _messageDisplay.AddSystemMessage($"Cancellation failed: {ex.Message}");
            }
        }

        #endregion

        #region Sidebar Methods

        private void BtnToggleSidebar_Click(object sender, RoutedEventArgs e)
        {
            _sidebarExpanded = !_sidebarExpanded;

            if (_sidebarExpanded)
            {
                SidebarColumn.Width = new GridLength(280);
                SidebarPanel.Visibility = Visibility.Visible;

                // Load conversations when opening sidebar
                _ = LoadConversationListAsync();
            }
            else
            {
                SidebarColumn.Width = new GridLength(0);
                SidebarPanel.Visibility = Visibility.Collapsed;
            }
        }

        private async void BtnNewChat_Click(object sender, RoutedEventArgs e)
        {
            // Clear current conversation
            _currentConversationId = null;
            _currentTaskId = null;

            // Clear chat UI and message history
            MessagePanel.Children.Clear();
            _messageHistory.Clear();

            // Show welcome panel for new chat
            WelcomePanel.Visibility = Visibility.Visible;

            // Create new session
            await InitializeConnectionAsync();

            // Close sidebar
            _sidebarExpanded = false;
            SidebarColumn.Width = new GridLength(0);
            SidebarPanel.Visibility = Visibility.Collapsed;

            TxtInput.Focus();
        }

        private async Task LoadConversationListAsync()
        {
            try
            {
                var token = await GetValidAccessTokenAsync();
                if (string.IsNullOrWhiteSpace(token))
                    return;

                _conversations = await _apiClient.GetConversationsAsync(50);

                // Update UI
                ConversationListPanel.Children.Clear();

                if (_conversations == null || _conversations.Count == 0)
                {
                    var emptyText = new TextBlock
                    {
                        Text = "No conversations yet",
                        Foreground = new SolidColorBrush(Color.FromRgb(82, 82, 91)),
                        FontSize = 13,
                        Margin = new Thickness(12, 8, 12, 8),
                        TextAlignment = TextAlignment.Center
                    };
                    ConversationListPanel.Children.Add(emptyText);
                    return;
                }

                foreach (var conversation in _conversations)
                {
                    var item = CreateConversationItem(conversation);
                    ConversationListPanel.Children.Add(item);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Structor] Failed to load conversations: {ex.Message}");
            }
        }

        private UIElement CreateConversationItem(ConversationSummary conversation)
        {
            var button = new Button
            {
                Style = (Style)FindResource("ConversationItemStyle"),
                Tag = conversation.Id
            };
            button.Click += OnConversationItemClick;

            var mainGrid = new Grid();
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Chat icon
            var iconBorder = new Border
            {
                Width = 32,
                Height = 32,
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromRgb(31, 31, 35)),
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var iconText = new TextBlock
            {
                Text = "💬",
                FontSize = 14,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            iconBorder.Child = iconText;
            Grid.SetColumn(iconBorder, 0);
            mainGrid.Children.Add(iconBorder);

            // Text content
            var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(textStack, 1);

            // Title
            var title = new TextBlock
            {
                Text = TruncateText(conversation.Title ?? "Chat", 28),
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(Color.FromRgb(250, 250, 250)),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            textStack.Children.Add(title);

            // Date
            var dateText = FormatConversationDate(conversation.UpdatedAt);
            var date = new TextBlock
            {
                Text = dateText,
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(113, 113, 122)),
                Margin = new Thickness(0, 2, 0, 0)
            };
            textStack.Children.Add(date);

            mainGrid.Children.Add(textStack);
            button.Content = mainGrid;

            // Highlight current conversation
            if (conversation.Id == _currentConversationId)
            {
                button.Background = new SolidColorBrush(Color.FromRgb(24, 24, 27));
                iconBorder.Background = new LinearGradientBrush(
                    Color.FromRgb(124, 58, 237),
                    Color.FromRgb(236, 72, 153),
                    45
                );
            }

            return button;
        }

        private async void OnConversationItemClick(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button button) || !(button.Tag is string conversationId))
                return;

            if (_isWaitingForResponse)
            {
                _messageDisplay.AddSystemMessage("Please wait for current response to complete.");
                return;
            }

            try
            {
                // Get project context
                string projectContext = _queryFacade.GetProjectContext();
                var settings = SettingsManager.Settings;

                // Resume conversation via API
                bool resumed = await _apiClient.ResumeConversationAsync(
                    conversationId,
                    projectContext,
                    settings.PreferredLanguage
                );

                if (!resumed)
                {
                    _messageDisplay.AddSystemMessage("Failed to resume conversation");
                    return;
                }

                _currentConversationId = conversationId;

                // Load message history
                var conversation = await _apiClient.GetConversationAsync(conversationId);

                // Hide welcome panel and clear chat UI
                WelcomePanel.Visibility = Visibility.Collapsed;
                MessagePanel.Children.Clear();

                // Clear and rebuild message history for feedback context
                _messageHistory.Clear();

                if (conversation.Messages != null)
                {
                    foreach (var msg in conversation.Messages)
                    {
                        if (msg.IsUser)
                        {
                            _messageDisplay.AddUserMessage(msg.Content);
                            TrackMessage("user", msg.Content);
                        }
                        else if (msg.IsAssistant)
                        {
                            _messageDisplay.AddAIMessage(msg.Content);
                            TrackMessage("assistant", msg.Content);
                        }
                        else if (msg.IsSystem)
                        {
                            _messageDisplay.AddSystemMessage(msg.Content);
                        }
                    }
                }

                // Close sidebar
                _sidebarExpanded = false;
                SidebarColumn.Width = new GridLength(0);
                SidebarPanel.Visibility = Visibility.Collapsed;

                // Update connection status
                UpdateConnectionStatus(true, "Ready");

                TxtInput.Focus();
            }
            catch (Exception ex)
            {
                _messageDisplay.AddSystemMessage($"Failed to resume conversation: {ex.Message}");
            }
        }

        private string FormatConversationDate(DateTime dateTime)
        {
            var now = DateTime.Now;
            var diff = now - dateTime;

            if (diff.TotalMinutes < 1)
                return "Just now";
            if (diff.TotalHours < 1)
                return $"{(int)diff.TotalMinutes}m ago";
            if (diff.TotalDays < 1)
                return $"{(int)diff.TotalHours}h ago";
            if (diff.TotalDays < 7)
                return $"{(int)diff.TotalDays}d ago";
            if (dateTime.Year == now.Year)
                return dateTime.ToString("MMM d");
            return dateTime.ToString("MMM d, yyyy");
        }

        #endregion

        #region Timeline Updates

        /// <summary>
        /// Update the timeline panel with current task status.
        /// </summary>
        private void UpdateTimelinePanel(TaskStatusInfo status)
        {
            if (status == null || status.Steps == null || status.Steps.Count == 0)
            {
                TimelinePanelContainer.Visibility = Visibility.Collapsed;
                return;
            }

            TimelinePanelContainer.Visibility = Visibility.Visible;

            // Update title
            if (!string.IsNullOrEmpty(status.PlanSummary))
            {
                TimelineTitle.Text = TruncateText(status.PlanSummary, 50);
            }
            else
            {
                TimelineTitle.Text = "Task Progress";
            }

            // Update steps
            TimelineSteps.Children.Clear();
            foreach (var step in status.Steps)
            {
                TimelineSteps.Children.Add(CreateStepItem(step));
            }

            // Update confirmation panel
            if (status.AwaitingConfirmation && status.PendingStep != null)
            {
                _pendingConfirmationStepId = status.PendingStep.Id;
                string message = "Proceed with this action?";
                if (!string.IsNullOrEmpty(status.PendingStep.ToolName))
                {
                    message = $"Execute {status.PendingStep.ToolName}?";
                }
                ConfirmationText.Text = message;
                ConfirmationPanel.Visibility = Visibility.Visible;
            }
            else
            {
                ConfirmationPanel.Visibility = Visibility.Collapsed;
            }
        }

        private UIElement CreateStepItem(StepInfo step)
        {
            var container = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            container.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            container.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            container.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Status indicator
            var indicator = new System.Windows.Shapes.Ellipse
            {
                Width = 10,
                Height = 10,
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            switch (step.Status)
            {
                case "completed":
                    indicator.Fill = new SolidColorBrush(Color.FromRgb(16, 185, 129)); // #10B981 Emerald
                    break;
                case "running":
                case "awaiting_tool":
                    indicator.Fill = new SolidColorBrush(Color.FromRgb(124, 58, 237)); // #7C3AED Purple
                    break;
                case "awaiting_confirmation":
                    indicator.Fill = new SolidColorBrush(Color.FromRgb(245, 158, 11)); // #F59E0B Amber
                    break;
                case "failed":
                    indicator.Fill = new SolidColorBrush(Color.FromRgb(239, 68, 68)); // #EF4444 Red
                    break;
                default:
                    indicator.Fill = new SolidColorBrush(Color.FromRgb(63, 63, 70)); // #3F3F46 Dark gray
                    break;
            }
            Grid.SetColumn(indicator, 0);
            container.Children.Add(indicator);

            // Step name
            var nameText = new TextBlock
            {
                Text = FormatAgentName(step.AgentName),
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(161, 161, 170)),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(nameText, 1);
            container.Children.Add(nameText);

            // Status text
            var statusText = new TextBlock
            {
                Text = FormatStatus(step.Status),
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(82, 82, 91)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            };
            Grid.SetColumn(statusText, 2);
            container.Children.Add(statusText);

            return container;
        }

        private string FormatAgentName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "Unknown";
            name = name.Replace("Agent", "");
            var result = System.Text.RegularExpressions.Regex.Replace(name, "([a-z])([A-Z])", "$1 $2");
            return result.Trim();
        }

        private string FormatStatus(string status)
        {
            if (string.IsNullOrEmpty(status)) return "";
            return status switch
            {
                "pending" => "Pending",
                "running" => "Running...",
                "awaiting_tool" => "Executing...",
                "awaiting_confirmation" => "Awaiting",
                "completed" => "Done",
                "failed" => "Failed",
                "skipped" => "Skipped",
                _ => status
            };
        }

        private string TruncateText(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
                return text;
            return text.Substring(0, maxLength) + "...";
        }

        #endregion

        #region Image Handling

        private void PasteImageFromClipboard()
        {
            try
            {
                if (Clipboard.ContainsImage())
                {
                    BitmapSource image = Clipboard.GetImage();
                    if (image != null)
                    {
                        _imageHandler.SetAttachedImage(image);
                    }
                }
            }
            catch (Exception ex)
            {
                _messageDisplay.AddSystemMessage($"Failed to paste image: {ex.Message}");
            }
        }

        private void OnImageAttachmentChanged(object sender, ImageAttachmentEventArgs e)
        {
            if (e.HasImage)
            {
                ImagePreview.Source = e.Image;
                ImageSizeText.Text = $"{e.Image.PixelWidth} × {e.Image.PixelHeight} px";
                ImagePreviewContainer.Visibility = Visibility.Visible;
            }
            else
            {
                ImagePreview.Source = null;
                ImagePreviewContainer.Visibility = Visibility.Collapsed;
            }
        }

        #endregion

        #region Window Lifecycle

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (_isClosing)
            {
                base.OnClosing(e);
                return;
            }

            _isClosing = true;

            // Unsubscribe from all events first
            UnsubscribeFromEvents();

            // Stop animations safely
            try
            {
                _thinkingAnimation?.Stop(this);
            }
            catch
            {
                // Ignore animation errors during close
            }

            // Cancel any pending operations
            try
            {
                _cancellationTokenSource?.Cancel();
            }
            catch
            {
                // Ignore cancellation errors
            }

            // Unregister Revit idling handler
            try
            {
                _commandHandler?.UnregisterIdlingHandler();
            }
            catch
            {
                // Ignore handler errors
            }

            // Disconnect synchronously to avoid async issues with Revit
            DisconnectApiSync();

            base.OnClosing(e);
        }

        private void UnsubscribeFromEvents()
        {
            try
            {
                if (_apiClient != null)
                {
                    _apiClient.Connected -= OnApiConnected;
                    _apiClient.Disconnected -= OnApiDisconnected;
                    _apiClient.Error -= OnApiError;
                    _apiClient.TokenInvalidated -= OnTokenInvalidated;
                }

                if (_taskApiClient != null)
                {
                    _taskApiClient.TaskStatusChanged -= OnTaskStatusChanged;
                    _taskApiClient.ToolCallReceived -= OnToolCallReceived;
                    _taskApiClient.ConfirmationRequired -= OnConfirmationRequired;
                    _taskApiClient.TaskCompleted -= OnTaskCompleted;
                    _taskApiClient.Error -= OnTaskApiError;
                    _taskApiClient.TokenInvalidated -= OnTokenInvalidated;
                }

                if (_imageHandler != null)
                {
                    _imageHandler.ImageAttachmentChanged -= OnImageAttachmentChanged;
                }

                if (_messageDisplay != null)
                {
                    _messageDisplay.FeedbackRequested -= OnFeedbackRequested;
                }
            }
            catch
            {
                // Ignore event unsubscription errors
            }
        }

        private void DisconnectApiSync()
        {
            if (_apiClient != null)
            {
                try
                {
                    // Fire and forget - don't wait for disconnect
                    _ = _apiClient.DisconnectAsync();
                }
                catch
                {
                    // Ignore disconnect errors
                }

                try
                {
                    _apiClient.Dispose();
                }
                catch
                {
                    // Ignore dispose errors
                }
            }
            
            // Dispose task API client
            try
            {
                _taskApiClient?.Dispose();
            }
            catch
            {
                // Ignore dispose errors
            }

            try
            {
                _firebaseAuthService?.Dispose();
            }
            catch
            {
                // Ignore dispose errors
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
        }

        #endregion

        #region Feedback

        /// <summary>
        /// Track a message for feedback context
        /// </summary>
        private void TrackMessage(string role, string content)
        {
            _messageHistory.Add(new ContextMessage { Role = role, Content = content });

            // Keep only last 10 messages
            while (_messageHistory.Count > 10)
            {
                _messageHistory.RemoveAt(0);
            }
        }

        /// <summary>
        /// Called when user clicks feedback button on a message
        /// </summary>
        private void OnFeedbackRequested(string messageContent, bool isPositive)
        {
            _pendingFeedbackMessage = messageContent;
            _pendingFeedbackIsPositive = isPositive;

            // Update dialog UI
            FeedbackEmoji.Text = isPositive ? "\uD83D\uDC4D" : "\uD83D\uDC4E";
            FeedbackTitle.Text = isPositive ? "Thanks for the positive feedback!" : "Sorry to hear that!";
            FeedbackCommentBox.Text = "";

            // Show dialog
            FeedbackOverlay.Visibility = Visibility.Visible;
            FeedbackCommentBox.Focus();
        }

        /// <summary>
        /// Close feedback dialog when clicking outside
        /// </summary>
        private void FeedbackOverlay_MouseDown(object sender, MouseButtonEventArgs e)
        {
            // Close dialog when clicking on the backdrop
            HideFeedbackDialog();
        }

        /// <summary>
        /// Submit feedback without comment
        /// </summary>
        private async void BtnFeedbackSkip_Click(object sender, RoutedEventArgs e)
        {
            await SubmitFeedbackAsync(null);
        }

        /// <summary>
        /// Submit feedback with comment
        /// </summary>
        private async void BtnFeedbackSubmit_Click(object sender, RoutedEventArgs e)
        {
            var comment = string.IsNullOrWhiteSpace(FeedbackCommentBox.Text) ? null : FeedbackCommentBox.Text.Trim();
            await SubmitFeedbackAsync(comment);
        }

        /// <summary>
        /// Submit feedback to API
        /// </summary>
        private async Task SubmitFeedbackAsync(string comment)
        {
            try
            {
                // Disable buttons during submission
                BtnFeedbackSkip.IsEnabled = false;
                BtnFeedbackSubmit.IsEnabled = false;

                // Get conversation ID - use current or session's conversation
                var conversationId = _currentConversationId ?? _apiClient.SessionId;
                if (string.IsNullOrEmpty(conversationId))
                {
                    _messageDisplay.AddSystemMessage("Cannot submit feedback: no active conversation");
                    HideFeedbackDialog();
                    return;
                }

                // Create copy of message history for context
                var contextMessages = new System.Collections.Generic.List<ContextMessage>(_messageHistory);

                // Submit feedback
                await _apiClient.SubmitFeedbackAsync(
                    conversationId,
                    _pendingFeedbackMessage,
                    _pendingFeedbackIsPositive,
                    contextMessages,
                    comment
                );

                HideFeedbackDialog();
            }
            catch (Exception ex)
            {
                _messageDisplay.AddSystemMessage($"Failed to submit feedback: {ex.Message}");
                HideFeedbackDialog();
            }
            finally
            {
                BtnFeedbackSkip.IsEnabled = true;
                BtnFeedbackSubmit.IsEnabled = true;
            }
        }

        /// <summary>
        /// Hide the feedback dialog
        /// </summary>
        private void HideFeedbackDialog()
        {
            FeedbackOverlay.Visibility = Visibility.Collapsed;
            _pendingFeedbackMessage = null;
        }

        #endregion
    }
}
