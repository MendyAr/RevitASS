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
using Autodesk.Revit.UI;
using Structor.Commands;
using Structor.Queries;
using Structor.Services;
using Structor.Services.FunctionRouting;
using Structor.UI.Components;
using Structor.Core.Configuration;

namespace Structor
{
    /// <summary>
    /// Dockable chat page for Revit AI assistant - implements IDockablePaneProvider
    /// for integration as a dockable sidebar panel in Revit.
    /// </summary>
    public partial class ChatPage : Page, IDockablePaneProvider
    {
        #region Static Instance

        /// <summary>
        /// Singleton instance for access from StructorApplication
        /// </summary>
        public static ChatPage Instance { get; private set; }

        #endregion

        #region Private Fields

        private QueryFacade _queryFacade;
        private readonly CloudApiClient _apiClient;
        private RevitCommandHandler _commandHandler;
        private FunctionRouter _functionRouter;
        private readonly MessageDisplay _messageDisplay;
        private readonly ImageHandler _imageHandler;
        private readonly FirebaseAuthService _firebaseAuthService;
        private readonly FirebaseTokenStore _firebaseTokenStore;
        private readonly SemaphoreSlim _authLock = new SemaphoreSlim(1, 1);
        private string _cachedAccessToken;
        private bool _authConfigNotified;
        private bool _connectionStarted;

        // Autodesk/Revit license info for account linking
        private string _autodeskId;
        private string _autodeskUsername;
        private bool _revitAccountLinked;

        private bool _isInitialized;
        private bool _isWaitingForResponse;
        private bool _isCleaningUp;
        private CancellationTokenSource _cancellationTokenSource;
        private Storyboard _thinkingAnimation;

        // Task API client for ADK agent system
        private readonly TaskApiClient _taskApiClient;
        private string _currentTaskId;
        private string _pendingConfirmationStepId;
        private bool _useTaskApi;

        // Chat history sidebar
        private bool _sidebarExpanded = false;
        private string _currentConversationId;
        private System.Collections.Generic.List<ConversationSummary> _conversations;

        // Feedback feature
        private System.Collections.Generic.List<ContextMessage> _messageHistory = new System.Collections.Generic.List<ContextMessage>();
        private string _pendingFeedbackMessage;
        private bool _pendingFeedbackIsPositive;

        #endregion

        #region Constructor

        public ChatPage()
        {
            Instance = this;
            InitializeComponent();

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

            // Initialize service components (FunctionRouter will be set when document is available)
            _messageDisplay = new MessageDisplay(MessagePanel, ScrollViewer, ResolveStyle);
            _imageHandler = new ImageHandler();

            // Wire up API client events
            _apiClient.Connected += OnApiConnected;
            _apiClient.Disconnected += OnApiDisconnected;
            _apiClient.Error += OnApiError;
            _apiClient.TokenInvalidated += OnTokenInvalidated;

            // Wire up Task API client events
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

            // Set initial connection status - waiting for document
            UpdateConnectionStatus(false, "Waiting...");

            // Page loaded event
            Loaded += OnPageLoaded;
        }

        #endregion

        #region IDockablePaneProvider Implementation

        public void SetupDockablePane(DockablePaneProviderData data)
        {
            // Set this Page as the framework element content
            data.FrameworkElement = this;

            // Configure initial state - open floating with a reasonable size
            // This gives better initial sizing than docked (which Revit controls)
            data.InitialState = new DockablePaneState();
            data.InitialState.SetFloatingRectangle(new Autodesk.Revit.DB.Rectangle(100, 100, 550, 750));

            // Keep the content alive when hidden for better performance
            data.EditorInteraction = new EditorInteraction(EditorInteractionType.KeepAlive);

            // Make it visible by default so user sees it immediately
            data.VisibleByDefault = true;
        }

        #endregion

        #region Document Context Updates

        /// <summary>
        /// Called by StructorApplication when active document changes.
        /// Updates the context for queries and commands.
        /// </summary>
        public void UpdateDocument(UIDocument uidoc, QueryFacade queryFacade, RevitCommandHandler commandHandler,
            string autodeskId, string autodeskUsername)
        {
            _queryFacade = queryFacade;
            _commandHandler = commandHandler;
            _autodeskId = autodeskId;
            _autodeskUsername = autodeskUsername;

            // Initialize FunctionRouter with facades
            _functionRouter = new FunctionRouter(_queryFacade, _commandHandler);

            // Initialize connection if not already done
            if (!_connectionStarted)
            {
                _connectionStarted = true;
                Dispatcher.InvokeAsync(async () => await InitializeConnectionAsync());
            }
            else if (_isInitialized)
            {
                // Already connected - just update status
                Dispatcher.InvokeAsync(() => UpdateConnectionStatus(true, "Ready"));
            }
        }

        #endregion

        #region Style Resolution

        private Style ResolveStyle(string styleName)
        {
            return (Style)FindResource(styleName);
        }

        #endregion

        #region Authentication

        private async Task<string> GetValidAccessTokenAsync()
        {
            // Fast path: return cached token if still valid
            if (!string.IsNullOrWhiteSpace(_cachedAccessToken) &&
                !FirebaseAuthService.IsTokenExpiring(_cachedAccessToken, TimeSpan.FromMinutes(2)))
            {
                return _cachedAccessToken;
            }

            // Slow path: need to refresh or get token
            if (!await _authLock.WaitAsync(TimeSpan.FromSeconds(30)))
            {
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
                        System.Diagnostics.Debug.WriteLine("[Structor] Token refresh failed: " + ex.Message);
                    }
                }

                // Need fresh login
                _authLock.Release();
                var loginToken = await PromptForLoginAsync();

                await _authLock.WaitAsync();
                _cachedAccessToken = loginToken;
                return loginToken;
            }
            finally
            {
                try { _authLock.Release(); } catch { }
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
                    FirebaseAuthSession session = loginResult.Session;

                    if (!string.IsNullOrWhiteSpace(session.IdToken))
                    {
                        _firebaseTokenStore.Save(session);
                        _cachedAccessToken = session.IdToken;

                        // Link Revit account to Firebase user
                        if (!_revitAccountLinked && !string.IsNullOrWhiteSpace(_autodeskId))
                        {
                            try
                            {
                                await _apiClient.LinkRevitAccountAsync(_autodeskId, _autodeskUsername);
                                _revitAccountLinked = true;
                            }
                            catch (Exception linkEx)
                            {
                                if (linkEx.Message.Contains("already linked"))
                                {
                                    retryCount++;
                                    if (retryCount >= maxRetries)
                                    {
                                        _messageDisplay.AddSystemMessage("This Revit license is linked to another account. Contact support.");
                                        return null;
                                    }
                                    errorMessage = "This Revit license is linked to another Structor account. (" + (maxRetries - retryCount) + " attempts remaining)";
                                    _firebaseTokenStore.Clear();
                                    _cachedAccessToken = null;
                                    continue;
                                }
                                System.Diagnostics.Debug.WriteLine("[Structor] Revit link warning: " + linkEx.Message);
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
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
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

        private void OnPageLoaded(object sender, RoutedEventArgs e)
        {
            // Focus input when page loads
            TxtInput.Focus();
        }

        private async Task InitializeConnectionAsync()
        {
            if (_queryFacade == null)
            {
                UpdateConnectionStatus(false, "No document");
                return;
            }

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(90));

            try
            {
                string projectContext = _queryFacade.GetProjectContext();
                var settings = SettingsManager.Settings;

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

                var sessionTask = _apiClient.CreateSessionAsync(
                    projectContext,
                    settings.PreferredLanguage
                );
                var sessionCompleted = await Task.WhenAny(sessionTask, Task.Delay(TimeSpan.FromSeconds(40), cts.Token));

                if (sessionCompleted != sessionTask)
                {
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
                _messageDisplay.AddSystemMessage("Connection error: " + ex.Message);
            }
        }

        private void UpdateConnectionStatus(bool connected, string text = null)
        {
            Dispatcher.Invoke(() =>
            {
                if (connected)
                {
                    StatusIndicator.Fill = new SolidColorBrush(Color.FromRgb(16, 185, 129));
                    StatusPulse.Fill = new SolidColorBrush(Color.FromRgb(16, 185, 129));
                    StatusText.Text = text ?? "Connected";
                }
                else
                {
                    StatusIndicator.Fill = new SolidColorBrush(Color.FromRgb(239, 68, 68));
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
                _messageDisplay.AddSystemMessage("Connection error: " + ex.Message);
            });
        }

        private void OnTokenInvalidated(object sender, EventArgs e)
        {
            System.Diagnostics.Debug.WriteLine("[Structor] Token invalidated - clearing cached tokens");

            _cachedAccessToken = null;
            _firebaseTokenStore.Clear();
            _revitAccountLinked = false;
            _isInitialized = false;

            Dispatcher.BeginInvoke(new Action(async () =>
            {
                try
                {
                    UpdateConnectionStatus(false, "Session expired");
                    await Task.Delay(500);

                    var token = await GetValidAccessTokenAsync();
                    if (!string.IsNullOrWhiteSpace(token))
                    {
                        await InitializeConnectionAsync();
                    }
                    else
                    {
                        _messageDisplay.AddSystemMessage("Sign in required to continue.");
                    }
                }
                catch (Exception ex)
                {
                    _messageDisplay.AddSystemMessage("Re-login failed: " + ex.Message);
                }
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        #endregion

        #region Task API Event Handlers

        private void OnTaskStatusChanged(object sender, TaskStatusEventArgs e)
        {
            Dispatcher.InvokeAsync(() => UpdateTimelinePanel(e.Status));
        }

        private void OnToolCallReceived(object sender, ToolCallEventArgs e)
        {
            Dispatcher.InvokeAsync(() =>
            {
                System.Diagnostics.Debug.WriteLine("[Structor] Tool call received: " + e.ToolCall.FunctionName);
            });
        }

        private void OnConfirmationRequired(object sender, ConfirmationEventArgs e)
        {
            Dispatcher.InvokeAsync(() =>
            {
                _pendingConfirmationStepId = e.Step.Id;
                string message = "Confirm: " + e.Step.AgentName;
                if (!string.IsNullOrEmpty(e.Step.ToolName))
                {
                    message = "Execute " + e.Step.ToolName + "?";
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
                    _messageDisplay.AddSystemMessage("Task failed: " + e.Result.Error);
                }

                TimelinePanelContainer.Visibility = Visibility.Collapsed;
                _currentTaskId = null;
            });
        }

        private void OnTaskApiError(object sender, Exception ex)
        {
            Dispatcher.InvokeAsync(() =>
            {
                _messageDisplay.AddSystemMessage("Task API error: " + ex.Message);
            });
        }

        #endregion

        #region Message Sending

        private async Task SendMessage()
        {
            string userText = TxtInput.Text.Trim();
            bool hasImage = _imageHandler.HasAttachedImage;

            if (string.IsNullOrWhiteSpace(userText) && !hasImage)
                return;

            if (!_isInitialized)
            {
                _messageDisplay.AddSystemMessage("Not connected. Please wait...");
                return;
            }

            WelcomePanel.Visibility = Visibility.Collapsed;

            var token = await GetValidAccessTokenAsync();
            if (string.IsNullOrWhiteSpace(token))
            {
                _messageDisplay.AddSystemMessage("Authentication required.");
                return;
            }

            if (_isWaitingForResponse)
                return;

            if (hasImage)
            {
                _messageDisplay.AddUserMessageWithImage(userText, _imageHandler.AttachedImage);
            }
            else
            {
                _messageDisplay.AddUserMessage(userText);
            }

            TrackMessage("user", userText);

            TxtInput.Clear();
            if (hasImage)
            {
                _imageHandler.ClearAttachedImage();
            }

            if (_useTaskApi && !hasImage)
            {
                await SendMessageViaTaskApiAsync(userText);
            }
            else
            {
                await SendMessageViaLegacyApiAsync(userText, hasImage);
            }
        }

        private async Task SendMessageViaTaskApiAsync(string userText)
        {
            ShowThinkingIndicator();
            _isWaitingForResponse = true;
            _cancellationTokenSource = new CancellationTokenSource();

            try
            {
                string projectContext = _queryFacade.GetProjectContext();
                string selectionContext = _queryFacade.GetSelectedElementsContext();
                string activeViewContext = _queryFacade.GetActiveViewContext();
                string elementCountsContext = _queryFacade.GetElementMassCountsContext();
                
                string enhancedUserText = userText;
                if (!string.IsNullOrWhiteSpace(selectionContext) || 
                    !string.IsNullOrWhiteSpace(activeViewContext) || 
                    !string.IsNullOrWhiteSpace(elementCountsContext))
                {
                    enhancedUserText += "\n\n--- CURRENT CONTEXT ---\n";
                    if (!string.IsNullOrWhiteSpace(activeViewContext)) 
                        enhancedUserText += activeViewContext + "\n";
                    if (!string.IsNullOrWhiteSpace(elementCountsContext)) 
                        enhancedUserText += elementCountsContext + "\n";
                    if (!string.IsNullOrWhiteSpace(selectionContext)) 
                        enhancedUserText += selectionContext;
                }

                var taskInfo = await _taskApiClient.CreateTaskAsync(
                    _apiClient.SessionId,
                    enhancedUserText,
                    projectContext,
                    _cancellationTokenSource.Token
                );

                _currentTaskId = taskInfo.TaskId;

                var result = await _taskApiClient.ProcessTaskAsync(
                    _currentTaskId,
                    async (funcName, args) =>
                    {
                        return await _functionRouter.ExecuteAsync(funcName, args);
                    },
                    async (step) => true,
                    100,
                    _cancellationTokenSource.Token
                );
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
                _messageDisplay.AddSystemMessage("Error: " + ex.Message);
            }
            finally
            {
                HideThinkingIndicator();
                _isWaitingForResponse = false;
                TxtInput.Focus();
            }
        }

        private async Task SendMessageViaLegacyApiAsync(string userText, bool hasImage)
        {
            ShowThinkingIndicator();
            _isWaitingForResponse = true;
            _cancellationTokenSource = new CancellationTokenSource();

            try
            {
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

                await ProcessResponseAsync(response);
            }
            catch (OperationCanceledException)
            {
                _messageDisplay.AddSystemMessage("Request cancelled");
            }
            catch (Exception ex)
            {
                _messageDisplay.AddSystemMessage("Error: " + ex.Message);
            }
            finally
            {
                HideThinkingIndicator();
                _isWaitingForResponse = false;
                TxtInput.Focus();
            }
        }

        private async Task ProcessResponseAsync(ChatResponse response)
        {
            while (!_cancellationTokenSource.IsCancellationRequested)
            {
                if (response.IsCancelled)
                {
                    return;
                }
                else if (response.IsError)
                {
                    _messageDisplay.AddSystemMessage("Error: " + response.Error);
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
                    string result = await _functionRouter.ExecuteAsync(
                        response.FunctionName,
                        response.FunctionArgs
                    );

                    if (_cancellationTokenSource.IsCancellationRequested)
                        return;

                    response = await _apiClient.SendFunctionResponseAsync(
                        response.FunctionName,
                        result,
                        _cancellationTokenSource.Token
                    );
                }
                else if (response.IsFunctionCalls)
                {
                    int callCount = response.FunctionCalls?.Count ?? 0;
                    _messageDisplay.AddSystemMessage("Executing " + callCount + " parallel calls...");

                    var functionResponses = new System.Collections.Generic.List<FunctionResponseItem>();

                    foreach (JObject funcCall in response.FunctionCalls)
                    {
                        if (_cancellationTokenSource.IsCancellationRequested)
                            return;

                        string funcName = funcCall["function_name"]?.ToString();
                        JObject funcArgs = funcCall["function_args"] as JObject;

                        if (string.IsNullOrEmpty(funcName))
                            continue;

                        string result = await _functionRouter.ExecuteAsync(
                            funcName,
                            funcArgs
                        );

                        functionResponses.Add(new FunctionResponseItem
                        {
                            FunctionName = funcName,
                            Result = result
                        });
                    }

                    if (_cancellationTokenSource.IsCancellationRequested)
                        return;

                    response = await _apiClient.SendMultipleFunctionResponsesAsync(
                        functionResponses,
                        _cancellationTokenSource.Token
                    );
                }
                else
                {
                    _messageDisplay.AddSystemMessage("Unknown response type: " + response.Type);
                    return;
                }
            }
        }

        private async void StopResponse()
        {
            if (_isWaitingForResponse)
            {
                _cancellationTokenSource?.Cancel();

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
            if (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                e.Handled = true;
                await SendMessage();
            }
            else if (e.Key == Key.Escape && _isWaitingForResponse)
            {
                e.Handled = true;
                StopResponse();
            }
        }

        private void TxtInput_PreviewKeyDown(object sender, KeyEventArgs e)
        {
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
                    _messageDisplay.AddSystemMessage("Failed to load image: " + ex.Message);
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
                _messageDisplay.AddSystemMessage("Confirmation failed: " + ex.Message);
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
                _messageDisplay.AddSystemMessage("Cancellation failed: " + ex.Message);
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
            _currentConversationId = null;
            _currentTaskId = null;

            MessagePanel.Children.Clear();
            _messageHistory.Clear();

            WelcomePanel.Visibility = Visibility.Visible;

            await InitializeConnectionAsync();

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
                System.Diagnostics.Debug.WriteLine("[Structor] Failed to load conversations: " + ex.Message);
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
                Text = "chat",
                FontSize = 14,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            iconBorder.Child = iconText;
            Grid.SetColumn(iconBorder, 0);
            mainGrid.Children.Add(iconBorder);

            var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(textStack, 1);

            var title = new TextBlock
            {
                Text = TruncateText(conversation.Title ?? "Chat", 28),
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(Color.FromRgb(250, 250, 250)),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            textStack.Children.Add(title);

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
                string projectContext = _queryFacade.GetProjectContext();
                var settings = SettingsManager.Settings;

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

                var conversation = await _apiClient.GetConversationAsync(conversationId);

                WelcomePanel.Visibility = Visibility.Collapsed;
                MessagePanel.Children.Clear();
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

                _sidebarExpanded = false;
                SidebarColumn.Width = new GridLength(0);
                SidebarPanel.Visibility = Visibility.Collapsed;

                UpdateConnectionStatus(true, "Ready");

                TxtInput.Focus();
            }
            catch (Exception ex)
            {
                _messageDisplay.AddSystemMessage("Failed to resume conversation: " + ex.Message);
            }
        }

        private string FormatConversationDate(DateTime dateTime)
        {
            var now = DateTime.Now;
            var diff = now - dateTime;

            if (diff.TotalMinutes < 1)
                return "Just now";
            if (diff.TotalHours < 1)
                return ((int)diff.TotalMinutes) + "m ago";
            if (diff.TotalDays < 1)
                return ((int)diff.TotalHours) + "h ago";
            if (diff.TotalDays < 7)
                return ((int)diff.TotalDays) + "d ago";
            if (dateTime.Year == now.Year)
                return dateTime.ToString("MMM d");
            return dateTime.ToString("MMM d, yyyy");
        }

        #endregion

        #region Timeline Updates

        private void UpdateTimelinePanel(TaskStatusInfo status)
        {
            if (status == null || status.Steps == null || status.Steps.Count == 0)
            {
                TimelinePanelContainer.Visibility = Visibility.Collapsed;
                return;
            }

            TimelinePanelContainer.Visibility = Visibility.Visible;

            if (!string.IsNullOrEmpty(status.PlanSummary))
            {
                TimelineTitle.Text = TruncateText(status.PlanSummary, 50);
            }
            else
            {
                TimelineTitle.Text = "Task Progress";
            }

            TimelineSteps.Children.Clear();
            foreach (var step in status.Steps)
            {
                TimelineSteps.Children.Add(CreateStepItem(step));
            }

            if (status.AwaitingConfirmation && status.PendingStep != null)
            {
                _pendingConfirmationStepId = status.PendingStep.Id;
                string message = "Proceed with this action?";
                if (!string.IsNullOrEmpty(status.PendingStep.ToolName))
                {
                    message = "Execute " + status.PendingStep.ToolName + "?";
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
                    indicator.Fill = new SolidColorBrush(Color.FromRgb(16, 185, 129));
                    break;
                case "running":
                case "awaiting_tool":
                    indicator.Fill = new SolidColorBrush(Color.FromRgb(124, 58, 237));
                    break;
                case "awaiting_confirmation":
                    indicator.Fill = new SolidColorBrush(Color.FromRgb(245, 158, 11));
                    break;
                case "failed":
                    indicator.Fill = new SolidColorBrush(Color.FromRgb(239, 68, 68));
                    break;
                default:
                    indicator.Fill = new SolidColorBrush(Color.FromRgb(63, 63, 70));
                    break;
            }
            Grid.SetColumn(indicator, 0);
            container.Children.Add(indicator);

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
            switch (status)
            {
                case "pending": return "Pending";
                case "running": return "Running...";
                case "awaiting_tool": return "Executing...";
                case "awaiting_confirmation": return "Awaiting";
                case "completed": return "Done";
                case "failed": return "Failed";
                case "skipped": return "Skipped";
                default: return status;
            }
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
                _messageDisplay.AddSystemMessage("Failed to paste image: " + ex.Message);
            }
        }

        private void OnImageAttachmentChanged(object sender, ImageAttachmentEventArgs e)
        {
            if (e.HasImage)
            {
                ImagePreview.Source = e.Image;
                ImageSizeText.Text = e.Image.PixelWidth + " x " + e.Image.PixelHeight + " px";
                ImagePreviewContainer.Visibility = Visibility.Visible;
            }
            else
            {
                ImagePreview.Source = null;
                ImagePreviewContainer.Visibility = Visibility.Collapsed;
            }
        }

        #endregion

        #region Cleanup

        /// <summary>
        /// Called by StructorApplication.OnShutdown when Revit is closing.
        /// </summary>
        public void Cleanup()
        {
            if (_isCleaningUp)
                return;

            _isCleaningUp = true;

            UnsubscribeFromEvents();

            try
            {
                _thinkingAnimation?.Stop(this);
            }
            catch { }

            try
            {
                _cancellationTokenSource?.Cancel();
            }
            catch { }

            DisconnectApiSync();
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
            catch { }
        }

        private void DisconnectApiSync()
        {
            if (_apiClient != null)
            {
                try
                {
                    _ = _apiClient.DisconnectAsync();
                }
                catch { }

                try
                {
                    _apiClient.Dispose();
                }
                catch { }
            }

            try
            {
                _taskApiClient?.Dispose();
            }
            catch { }

            try
            {
                _firebaseAuthService?.Dispose();
            }
            catch { }
        }

        #endregion

        #region Feedback

        private void TrackMessage(string role, string content)
        {
            _messageHistory.Add(new ContextMessage { Role = role, Content = content });

            while (_messageHistory.Count > 10)
            {
                _messageHistory.RemoveAt(0);
            }
        }

        private void OnFeedbackRequested(string messageContent, bool isPositive)
        {
            _pendingFeedbackMessage = messageContent;
            _pendingFeedbackIsPositive = isPositive;

            FeedbackEmoji.Text = isPositive ? "thumbsup" : "thumbsdown";
            FeedbackTitle.Text = isPositive ? "Thanks for the positive feedback!" : "Sorry to hear that!";
            FeedbackCommentBox.Text = "";

            FeedbackOverlay.Visibility = Visibility.Visible;
            FeedbackCommentBox.Focus();
        }

        private void FeedbackOverlay_MouseDown(object sender, MouseButtonEventArgs e)
        {
            HideFeedbackDialog();
        }

        private async void BtnFeedbackSkip_Click(object sender, RoutedEventArgs e)
        {
            await SubmitFeedbackAsync(null);
        }

        private async void BtnFeedbackSubmit_Click(object sender, RoutedEventArgs e)
        {
            var comment = string.IsNullOrWhiteSpace(FeedbackCommentBox.Text) ? null : FeedbackCommentBox.Text.Trim();
            await SubmitFeedbackAsync(comment);
        }

        private async Task SubmitFeedbackAsync(string comment)
        {
            try
            {
                BtnFeedbackSkip.IsEnabled = false;
                BtnFeedbackSubmit.IsEnabled = false;

                var conversationId = _currentConversationId ?? _apiClient.SessionId;
                if (string.IsNullOrEmpty(conversationId))
                {
                    _messageDisplay.AddSystemMessage("Cannot submit feedback: no active conversation");
                    HideFeedbackDialog();
                    return;
                }

                var contextMessages = new System.Collections.Generic.List<ContextMessage>(_messageHistory);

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
                _messageDisplay.AddSystemMessage("Failed to submit feedback: " + ex.Message);
                HideFeedbackDialog();
            }
            finally
            {
                BtnFeedbackSkip.IsEnabled = true;
                BtnFeedbackSubmit.IsEnabled = true;
            }
        }

        private void HideFeedbackDialog()
        {
            FeedbackOverlay.Visibility = Visibility.Collapsed;
            _pendingFeedbackMessage = null;
        }

        #endregion
    }
}
