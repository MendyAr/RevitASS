using System;
using System.IO;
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
using Structor.Services.FunctionRouting;
using Structor.UI.Components;

namespace Structor
{
    /// <summary>
    /// Chat window for Revit AI assistant - handles WebSocket communication,
    /// message display, image attachments, and function routing.
    /// </summary>
    public partial class ChatWindow : Window
    {
        #region Private Fields

        private readonly QueryFacade _queryFacade;
        private readonly WebSocketClient _wsClient;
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

            // Initialize service components
            _wsClient = new WebSocketClient("ws://localhost:8765");
            _functionRouter = new FunctionRouter(_queryFacade, _commandHandler);
            _messageDisplay = new MessageDisplay(MessagePanel, ScrollViewer, ResolveStyle);
            _imageHandler = new ImageHandler();

            // Wire up WebSocket events
            _wsClient.Connected += OnWebSocketConnected;
            _wsClient.Disconnected += OnWebSocketDisconnected;
            _wsClient.MessageReceived += OnWebSocketMessageReceived;
            _wsClient.Error += OnWebSocketError;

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
            bool connected = await _wsClient.ConnectAsync();
            if (!connected)
            {
                UpdateConnectionStatus(false, "Offline");
                _messageDisplay.AddSystemMessage("Failed to connect to MCP server");
                _messageDisplay.AddSystemMessage("Make sure the Python server is running on localhost:8765");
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

        #region WebSocket Event Handlers

        private async void OnWebSocketConnected(object sender, EventArgs e)
        {
            await Dispatcher.InvokeAsync(() =>
            {
                UpdateConnectionStatus(true, "Connected");
            });

            // Send project context for initialization
            string projectContext = _queryFacade.GetProjectContext();
            bool sent = await _wsClient.SendInitAsync(projectContext);

            if (!sent)
            {
                await Dispatcher.InvokeAsync(() =>
                {
                    _messageDisplay.AddSystemMessage("Failed to initialize conversation");
                });
            }
        }

        private async void OnWebSocketDisconnected(object sender, EventArgs e)
        {
            await Dispatcher.InvokeAsync(() =>
            {
                UpdateConnectionStatus(false, "Disconnected");
                _isInitialized = false;
                HideThinkingIndicator();
            });
        }

        private async void OnWebSocketMessageReceived(object sender, string message)
        {
            try
            {
                var json = JObject.Parse(message);
                string messageType = json["type"]?.ToString();

                await Dispatcher.InvokeAsync(() =>
                {
                    ProcessServerMessage(messageType, json);
                });
            }
            catch (Exception ex)
            {
                await Dispatcher.InvokeAsync(() =>
                {
                    _messageDisplay.AddSystemMessage($"Error parsing server message: {ex.Message}");
                });
            }
        }

        private void OnWebSocketError(object sender, Exception ex)
        {
            Dispatcher.InvokeAsync(() =>
            {
                UpdateConnectionStatus(false, "Error");
                _messageDisplay.AddSystemMessage($"Connection error: {ex.Message}");
            });
        }

        #endregion

        #region Server Message Processing

        private async void ProcessServerMessage(string messageType, JObject json)
        {
            switch (messageType)
            {
                case "init_success":
                    _isInitialized = true;
                    UpdateConnectionStatus(true, "Ready");
                    _messageDisplay.AddSystemMessage("Ready! Ask me anything about your Revit project.");
                    break;

                case "ai_response":
                    HideThinkingIndicator();
                    string aiMessage = json["message"]?.ToString();
                    if (!string.IsNullOrEmpty(aiMessage))
                    {
                        _messageDisplay.AddAIMessage(aiMessage);
                    }
                    break;

                case "function_call":
                    await ProcessFunctionCall(json);
                    break;

                case "error":
                    HideThinkingIndicator();
                    string error = json["error"]?.ToString();
                    _messageDisplay.AddSystemMessage($"Error: {error}");
                    break;

                default:
                    // Unknown message type - ignore
                    break;
            }
        }

        private async Task ProcessFunctionCall(JObject json)
        {
            string functionName = json["function_name"]?.ToString();
            var functionArgs = json["function_args"] as JObject;

            if (string.IsNullOrEmpty(functionName))
                return;

            // Execute function via router
            string result = await _functionRouter.ExecuteAsync(functionName, functionArgs);

            // Send result back to server if not cancelled
            if (!(_cancellationTokenSource?.IsCancellationRequested ?? false))
            {
                await _wsClient.SendFunctionResponseAsync(functionName, result);
            }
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

            // Send to server
            bool sent;
            if (hasImage)
            {
                sent = await _wsClient.SendUserMessageWithImageAsync(userText, _imageHandler.AttachedImageBase64);
                _imageHandler.ClearAttachedImage();
            }
            else
            {
                sent = await _wsClient.SendUserMessageAsync(userText);
            }

            if (!sent)
            {
                HideThinkingIndicator();
                _isWaitingForResponse = false;
                _messageDisplay.AddSystemMessage("Failed to send message");
            }

            TxtInput.Focus();
        }

        private async void StopResponse()
        {
            if (_isWaitingForResponse)
            {
                _cancellationTokenSource?.Cancel();
                _isWaitingForResponse = false;
                HideThinkingIndicator();

                await _wsClient.SendCancelAsync();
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

        protected override async void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (_isClosing)
            {
                base.OnClosing(e);
                return;
            }

            _isClosing = true;

            // Unsubscribe from all events to prevent callbacks during cleanup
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
            _cancellationTokenSource?.Cancel();

            // Unregister Revit idling handler
            _commandHandler?.UnregisterIdlingHandler();

            // Disconnect WebSocket gracefully
            await DisconnectWebSocketAsync();

            base.OnClosing(e);
        }

        private void UnsubscribeFromEvents()
        {
            if (_wsClient != null)
            {
                _wsClient.Connected -= OnWebSocketConnected;
                _wsClient.Disconnected -= OnWebSocketDisconnected;
                _wsClient.MessageReceived -= OnWebSocketMessageReceived;
                _wsClient.Error -= OnWebSocketError;
            }

            if (_imageHandler != null)
            {
                _imageHandler.ImageAttachmentChanged -= OnImageAttachmentChanged;
            }
        }

        private async Task DisconnectWebSocketAsync()
        {
            if (_wsClient != null)
            {
                try
                {
                    await _wsClient.DisconnectAsync();
                }
                catch
                {
                    // Ignore disconnect errors during close
                }
                finally
                {
                    _wsClient.Dispose();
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
