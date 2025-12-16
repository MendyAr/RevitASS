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

        private bool _isInitialized;
        private bool _isWaitingForResponse;
        private bool _isClosing;
        private CancellationTokenSource _cancellationTokenSource;
        private Storyboard _thinkingAnimation;

        #endregion

        #region Constructor

        public ChatWindow(QueryFacade queryFacade, RevitCommandHandler commandHandler)
        {
            InitializeComponent();

            _queryFacade = queryFacade ?? throw new ArgumentNullException(nameof(queryFacade));
            _commandHandler = commandHandler ?? throw new ArgumentNullException(nameof(commandHandler));

            // Load settings and initialize cloud API client
            var settings = SettingsManager.Settings;
            _apiClient = new CloudApiClient(settings.CloudApiUrl, settings.ApiKey);

            // Initialize service components
            _functionRouter = new FunctionRouter(_queryFacade, _commandHandler);
            _messageDisplay = new MessageDisplay(MessagePanel, ScrollViewer, ResolveStyle);
            _imageHandler = new ImageHandler();

            // Wire up API client events
            _apiClient.Connected += OnApiConnected;
            _apiClient.Disconnected += OnApiDisconnected;
            _apiClient.Error += OnApiError;

            // Wire up image handler events
            _imageHandler.ImageAttachmentChanged += OnImageAttachmentChanged;

            // Wire up UI input events
            TxtInput.TextChanged += OnInputTextChanged;
            TxtInput.GotFocus += OnInputGotFocus;
            TxtInput.LostFocus += OnInputLostFocus;

            // Initialize thinking animation
            _thinkingAnimation = (Storyboard)FindResource("ThinkingAnimation");

            // Set initial connection status
            UpdateConnectionStatus(false, "Connecting...");

            // Begin async connection
            _ = InitializeConnectionAsync();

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

        #region Connection Management

        private async Task InitializeConnectionAsync()
        {
            try
            {
                // Get project context
                string projectContext = _queryFacade.GetProjectContext();
                var settings = SettingsManager.Settings;

                // Create session with cloud API
                bool connected = await _apiClient.CreateSessionAsync(
                    projectContext,
                    settings.PreferredLanguage
                );

                if (!connected)
                {
                    UpdateConnectionStatus(false, "Offline");
                    _messageDisplay.AddSystemMessage("Failed to connect to cloud server");
                    _messageDisplay.AddSystemMessage($"Check settings at: %AppData%\\Structor\\settings.json");
                }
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
                    StatusIndicator.Fill = new SolidColorBrush(Color.FromRgb(16, 185, 129)); // Green
                    StatusText.Text = text ?? "Connected";
                }
                else
                {
                    StatusIndicator.Fill = new SolidColorBrush(Color.FromRgb(239, 68, 68)); // Red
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
                _messageDisplay.AddSystemMessage("Ready! Ask me anything about your Revit project.");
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

            // Clear input and prepare for response
            TxtInput.Clear();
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
                    _imageHandler.ClearAttachedImage();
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
                await _apiClient.CancelAsync();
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
                }

                if (_imageHandler != null)
                {
                    _imageHandler.ImageAttachmentChanged -= OnImageAttachmentChanged;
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
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
        }

        #endregion
    }
}
