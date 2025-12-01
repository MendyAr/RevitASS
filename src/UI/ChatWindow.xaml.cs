using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Newtonsoft.Json.Linq;
using System.Threading.Tasks;
using Autodesk.Revit.UI;
using RevitGeminiChat.Commands;

namespace RevitGeminiChat
{
    public partial class ChatWindow : Window
    {
        private readonly RevitContextProvider _contextProvider;
        private readonly WebSocketClient _wsClient;
        private readonly RevitCommandHandler _commandHandler;
        private bool _isInitialized;
        private bool _isWaitingForResponse;
        private CancellationTokenSource _cancellationTokenSource;

        // Image attachment support
        private BitmapSource _attachedImage;
        private string _attachedImageBase64;

        // Animation
        private Storyboard _thinkingAnimation;

        public ChatWindow(RevitContextProvider contextProvider, RevitCommandHandler commandHandler)
        {
            InitializeComponent();

            _contextProvider = contextProvider ?? throw new ArgumentNullException(nameof(contextProvider));
            _commandHandler = commandHandler ?? throw new ArgumentNullException(nameof(commandHandler));
            _wsClient = new WebSocketClient("ws://localhost:8765");

            // Setup WebSocket event handlers
            _wsClient.Connected += OnWebSocketConnected;
            _wsClient.Disconnected += OnWebSocketDisconnected;
            _wsClient.MessageReceived += OnWebSocketMessageReceived;
            _wsClient.Error += OnWebSocketError;

            // Setup UI event handlers
            TxtInput.TextChanged += TxtInput_TextChanged;
            TxtInput.GotFocus += TxtInput_GotFocus;
            TxtInput.LostFocus += TxtInput_LostFocus;

            // Initialize animation
            _thinkingAnimation = (Storyboard)FindResource("ThinkingAnimation");

            // Set initial status
            UpdateConnectionStatus(false, "Connecting...");

            // Connect to WebSocket server
            _ = InitializeConnectionAsync();

            // Focus on input box
            TxtInput.Focus();
        }

        private void TxtInput_TextChanged(object sender, TextChangedEventArgs e)
        {
            // Show/hide placeholder based on text content
            PlaceholderText.Visibility = string.IsNullOrEmpty(TxtInput.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void TxtInput_GotFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(TxtInput.Text))
            {
                PlaceholderText.Visibility = Visibility.Collapsed;
            }
        }

        private void TxtInput_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(TxtInput.Text))
            {
                PlaceholderText.Visibility = Visibility.Visible;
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

        private async Task InitializeConnectionAsync()
        {
            bool connected = await _wsClient.ConnectAsync();
            if (!connected)
            {
                UpdateConnectionStatus(false, "Offline");
                AddSystemMessage("Failed to connect to MCP server");
                AddSystemMessage("Make sure the Python server is running on localhost:8765");
            }
        }

        private async void OnWebSocketConnected(object sender, EventArgs e)
        {
            await Dispatcher.InvokeAsync(() =>
            {
                UpdateConnectionStatus(true, "Connected");
            });

            // Send initialization message with project context
            string projectContext = _contextProvider.GetProjectContext();
            bool sent = await _wsClient.SendInitAsync(projectContext);

            if (!sent)
            {
                await Dispatcher.InvokeAsync(() =>
                {
                    AddSystemMessage("Failed to initialize conversation");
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
                    HandleServerMessage(messageType, json);
                });
            }
            catch (Exception ex)
            {
                await Dispatcher.InvokeAsync(() =>
                {
                    AddSystemMessage($"Error parsing server message: {ex.Message}");
                });
            }
        }

        private void OnWebSocketError(object sender, Exception ex)
        {
            Dispatcher.InvokeAsync(() =>
            {
                UpdateConnectionStatus(false, "Error");
                AddSystemMessage($"Connection error: {ex.Message}");
            });
        }

        private async void BtnSend_Click(object sender, RoutedEventArgs e)
        {
            await SendMessage();
        }

        private void BtnStop_Click(object sender, RoutedEventArgs e)
        {
            StopResponse();
        }

        private async void StopResponse()
        {
            if (_isWaitingForResponse)
            {
                _cancellationTokenSource?.Cancel();
                _isWaitingForResponse = false;
                HideThinkingIndicator();

                // Send cancel request to server
                await _wsClient.SendCancelAsync();

                AddSystemMessage("Response stopped");
            }
        }

        private async void TxtInput_KeyDown(object sender, KeyEventArgs e)
        {
            // Send message when Enter is pressed (without Shift)
            if (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                e.Handled = true;
                await SendMessage();
            }
            // Stop response with Escape
            else if (e.Key == Key.Escape && _isWaitingForResponse)
            {
                e.Handled = true;
                StopResponse();
            }
        }

        private void TxtInput_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Handle Ctrl+V for image paste
            if (e.Key == Key.V && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                if (Clipboard.ContainsImage())
                {
                    e.Handled = true;
                    PasteImageFromClipboard();
                }
            }
        }

        private void PasteImageFromClipboard()
        {
            try
            {
                if (Clipboard.ContainsImage())
                {
                    BitmapSource image = Clipboard.GetImage();
                    if (image != null)
                    {
                        SetAttachedImage(image);
                    }
                }
            }
            catch (Exception ex)
            {
                AddSystemMessage($"Failed to paste image: {ex.Message}");
            }
        }

        private void BtnAttachImage_Click(object sender, RoutedEventArgs e)
        {
            // Open file dialog to select image
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Filter = "Image files (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif|All files (*.*)|*.*",
                Title = "Select an image to attach"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                try
                {
                    BitmapImage bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(openFileDialog.FileName);
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    bitmap.Freeze();

                    SetAttachedImage(bitmap);
                }
                catch (Exception ex)
                {
                    AddSystemMessage($"Failed to load image: {ex.Message}");
                }
            }
        }

        private void BtnRemoveImage_Click(object sender, RoutedEventArgs e)
        {
            ClearAttachedImage();
        }

        private void SetAttachedImage(BitmapSource image)
        {
            _attachedImage = image;

            // Convert to base64 for sending to server
            _attachedImageBase64 = ConvertImageToBase64(image);

            // Update UI
            ImagePreview.Source = image;
            ImageSizeText.Text = $"{image.PixelWidth} × {image.PixelHeight} px";
            ImagePreviewContainer.Visibility = Visibility.Visible;
        }

        private void ClearAttachedImage()
        {
            _attachedImage = null;
            _attachedImageBase64 = null;
            ImagePreview.Source = null;
            ImagePreviewContainer.Visibility = Visibility.Collapsed;
        }

        private string ConvertImageToBase64(BitmapSource image)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                // Use PNG encoder for best quality
                PngBitmapEncoder encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                encoder.Save(ms);

                byte[] imageBytes = ms.ToArray();
                return Convert.ToBase64String(imageBytes);
            }
        }

        private async Task SendMessage()
        {
            string userText = TxtInput.Text.Trim();
            bool hasImage = !string.IsNullOrEmpty(_attachedImageBase64);

            // Don't send empty messages (unless there's an image)
            if (string.IsNullOrWhiteSpace(userText) && !hasImage)
                return;

            // Check if initialized
            if (!_isInitialized)
            {
                AddSystemMessage("Not connected. Please wait...");
                return;
            }

            // Don't send if already waiting
            if (_isWaitingForResponse)
            {
                return;
            }

            // Add user message bubble (with image indicator if applicable)
            if (hasImage)
            {
                AddUserMessageWithImage(userText, _attachedImage);
            }
            else
            {
                AddUserMessage(userText);
            }

            TxtInput.Clear();

            // Show thinking indicator
            ShowThinkingIndicator();
            _isWaitingForResponse = true;
            _cancellationTokenSource = new CancellationTokenSource();

            // Send message to MCP server via WebSocket
            bool sent;
            if (hasImage)
            {
                sent = await _wsClient.SendUserMessageWithImageAsync(userText, _attachedImageBase64);
                ClearAttachedImage();
            }
            else
            {
                sent = await _wsClient.SendUserMessageAsync(userText);
            }

            if (!sent)
            {
                HideThinkingIndicator();
                _isWaitingForResponse = false;
                AddSystemMessage("Failed to send message");
            }

            // Focus back to input
            TxtInput.Focus();
        }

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

        /// <summary>
        /// Handle messages received from MCP server
        /// </summary>
        private async void HandleServerMessage(string messageType, JObject json)
        {
            switch (messageType)
            {
                case "init_success":
                    _isInitialized = true;
                    UpdateConnectionStatus(true, "Ready");
                    AddSystemMessage("Ready! Ask me anything about your Revit project.");
                    break;

                case "ai_response":
                    // AI's text response
                    HideThinkingIndicator();
                    string aiMessage = json["message"]?.ToString();
                    if (!string.IsNullOrEmpty(aiMessage))
                    {
                        AddAIMessage(aiMessage);
                    }
                    break;

                case "function_call":
                    // Server wants us to execute a function
                    string functionName = json["function_name"]?.ToString();
                    var functionArgs = json["function_args"] as JObject;

                    if (!string.IsNullOrEmpty(functionName))
                    {
                        // Execute the function (async for write operations)
                        string result = await ExecuteFunctionAsync(functionName, functionArgs);

                        // Send result back to server (if not cancelled)
                        if (!_cancellationTokenSource?.IsCancellationRequested ?? true)
                        {
                            await _wsClient.SendFunctionResponseAsync(functionName, result);
                        }
                    }
                    break;

                case "error":
                    HideThinkingIndicator();
                    string error = json["error"]?.ToString();
                    AddSystemMessage($"Error: {error}");
                    break;

                default:
                    break;
            }
        }

        /// <summary>
        /// Executes a function call from MCP server and returns the result
        /// Uses async for write operations via Idling event
        /// </summary>
        private async Task<string> ExecuteFunctionAsync(string functionName, JObject args)
        {
            try
            {
                // Check if it's a query function (can be executed directly)
                switch (functionName)
                {
                    // Query functions - execute directly (read-only operations)
                    case "findElementsBetweenGrids":
                        return _contextProvider.FindElementsBetweenGrids(
                            args["gridName1"]?.ToString(),
                            args["gridName2"]?.ToString(),
                            args["levelName"]?.ToString(),
                            args["categoryName"]?.ToString()
                        );

                    case "findElementsByCategory":
                        return _contextProvider.FindElementsByCategory(
                            args["categoryName"]?.ToString(),
                            args["levelName"]?.ToString(),
                            args["limit"]?.ToObject<int>() ?? 50
                        );

                    case "findElementsByLevel":
                        return _contextProvider.FindElementsByLevel(
                            args["levelName"]?.ToString(),
                            args["categoryName"]?.ToString(),
                            args["limit"]?.ToObject<int>() ?? 50
                        );

                    case "getElementDetails":
                        return _contextProvider.GetElementDetails(
                            args["elementId"]?.ToString()
                        );

                    case "listAllGrids":
                        return _contextProvider.ListAllGrids();

                    case "getFloorsByLevel":
                        return _contextProvider.GetFloorsByLevel(
                            args["levelName"]?.ToString(),
                            args["includeDetails"]?.ToObject<bool>() ?? true
                        );

                    case "getWallsByType":
                        return _contextProvider.GetWallsByType(
                            args["wallFunction"]?.ToString() ?? "all",
                            args["levelName"]?.ToString(),
                            args["includeDetails"]?.ToObject<bool>() ?? true
                        );

                    case "listAllLevels":
                        return _contextProvider.ListAllLevels();

                    case "getProjectStatistics":
                        return _contextProvider.GetProjectStatistics(
                            args["includeByLevel"]?.ToObject<bool>() ?? false
                        );

                    case "listAllWallTypes":
                        return _contextProvider.ListAllWallTypes();

                    case "listAllDoorTypes":
                        return _contextProvider.ListAllDoorTypes();

                    case "listAllWindowTypes":
                        return _contextProvider.ListAllWindowTypes();

                    case "calculateElementVolume":
                        return _contextProvider.CalculateElementVolume(
                            args["categoryName"]?.ToString(),
                            args["levelName"]?.ToString(),
                            args["wallFunction"]?.ToString(),
                            args["includeDetails"]?.ToObject<bool>() ?? true
                        );

                    case "findOverlappingElements":
                        return _contextProvider.FindOverlappingElements(
                            args["categoryName"]?.ToString(),
                            args["levelName"]?.ToString(),
                            args["tolerance"]?.ToObject<double>() ?? 10
                        );

                    case "findElementsByDimensions":
                        return _contextProvider.FindElementsByDimensions(
                            args["categoryName"]?.ToString(),
                            args["minHeight"]?.ToObject<double?>(),
                            args["maxHeight"]?.ToObject<double?>(),
                            args["minWidth"]?.ToObject<double?>(),
                            args["maxWidth"]?.ToObject<double?>(),
                            args["levelName"]?.ToString(),
                            args["listElements"]?.ToObject<bool>() ?? true
                        );

                    case "measureDistanceBetweenElements":
                        return _contextProvider.MeasureDistanceBetweenElements(
                            args["elementId1"]?.ToString(),
                            args["elementId2"]?.ToString(),
                            args["categoryName"]?.ToString(),
                            args["levelName"]?.ToString(),
                            args["analysisType"]?.ToString() ?? "statistics",
                            args["maxResults"]?.ToObject<int>() ?? 10
                        );

                    case "findMultiLevelElements":
                        return _contextProvider.FindMultiLevelElements(
                            args["categoryName"]?.ToString(),
                            args["minLevelsSpanned"]?.ToObject<int>() ?? 2,
                            args["includeDetails"]?.ToObject<bool>() ?? true,
                            args["maxResults"]?.ToObject<int>() ?? 50
                        );

                    case "findDisconnectedElements":
                        return _contextProvider.FindDisconnectedElements(
                            args["checkType"]?.ToString(),
                            args["levelName"]?.ToString(),
                            args["tolerance"]?.ToObject<double>() ?? 10,
                            args["includeDetails"]?.ToObject<bool>() ?? true,
                            args["maxResults"]?.ToObject<int>() ?? 50
                        );

                    case "analyzeFloorConnections":
                        return _contextProvider.AnalyzeFloorConnections(
                            args["analysisType"]?.ToString(),
                            args["floorId"]?.ToString(),
                            args["levelName"]?.ToString(),
                            args["minConnections"]?.ToObject<int>() ?? 3,
                            args["tolerance"]?.ToObject<double>() ?? 15,
                            args["includeDetails"]?.ToObject<bool>() ?? true,
                            args["maxResults"]?.ToObject<int>() ?? 50
                        );

                    case "getWallOpenings":
                        return _contextProvider.GetWallOpenings(
                            args["wallId"]?.ToString(),
                            args["includeDetails"]?.ToObject<bool>() ?? true
                        );

                    case "analyzeWallOpenings":
                        return _contextProvider.AnalyzeWallOpenings(
                            args["levelName"]?.ToString(),
                            args["wallFunction"]?.ToString(),
                            args["includeDetails"]?.ToObject<bool>() ?? true
                        );

                    case "getOpeningsByType":
                        return _contextProvider.GetOpeningsByType(
                            args["openingType"]?.ToString(),
                            args["levelName"]?.ToString(),
                            args["includeDetails"]?.ToObject<bool>() ?? true,
                            args["limit"]?.ToObject<int>() ?? 50
                        );

                    // Command functions - execute via Idling event (write operations)
                    // These run asynchronously and return when Revit processes them
                    case "createWall":
                    case "modifyElementParameter":
                    case "deleteElement":
                    case "deleteElementsByFilter":
                    case "moveElement":
                    case "createDoor":
                    case "createWindow":
                    case "createFloor":
                    case "createRoom":
                    case "createColumn":
                    case "createBeam":
                    case "createCeiling":
                    case "createGrid":
                    case "createLevel":
                    case "deleteElementsBetweenGrids":
                    case "copyElement":
                    case "copyElementToLevel":
                    case "rotateElement":
                        return await _commandHandler.ExecuteCommandAsync(functionName, args);

                    default:
                        return $"Error: Unknown function '{functionName}'";
                }
            }
            catch (Exception ex)
            {
                return $"Error executing function '{functionName}': {ex.Message}";
            }
        }

        private void AddUserMessage(string message)
        {
            var border = new Border
            {
                Style = (Style)FindResource("UserMessageStyle")
            };

            var textBlock = new TextBlock
            {
                Text = message,
                Foreground = Brushes.White,
                FontSize = 14,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 22,
                FontFamily = new FontFamily("Segoe UI, Arial, David, Tahoma")
            };

            // Detect dominant direction based on first significant character
            var direction = GetTextDirection(message);
            textBlock.FlowDirection = direction;
            textBlock.TextAlignment = direction == FlowDirection.RightToLeft ? TextAlignment.Right : TextAlignment.Left;

            border.Child = textBlock;
            MessagePanel.Children.Add(border);
            ScrollToBottom();
        }

        private void AddUserMessageWithImage(string message, BitmapSource image)
        {
            var border = new Border
            {
                Style = (Style)FindResource("UserMessageStyle")
            };

            var stackPanel = new StackPanel();

            // Add image thumbnail
            if (image != null)
            {
                var imageBorder = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Margin = new Thickness(0, 0, 0, 8),
                    MaxWidth = 280,
                    MaxHeight = 200
                };

                var imageControl = new Image
                {
                    Source = image,
                    Stretch = Stretch.Uniform
                };

                imageBorder.Child = imageControl;
                stackPanel.Children.Add(imageBorder);
            }

            // Add text if present
            if (!string.IsNullOrWhiteSpace(message))
            {
                var textBlock = new TextBlock
                {
                    Text = message,
                    Foreground = Brushes.White,
                    FontSize = 14,
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 22,
                    FontFamily = new FontFamily("Segoe UI, Arial, David, Tahoma")
                };

                // Detect dominant direction
                var direction = GetTextDirection(message);
                textBlock.FlowDirection = direction;
                textBlock.TextAlignment = direction == FlowDirection.RightToLeft ? TextAlignment.Right : TextAlignment.Left;

                stackPanel.Children.Add(textBlock);
            }

            border.Child = stackPanel;
            MessagePanel.Children.Add(border);
            ScrollToBottom();
        }

        private void AddAIMessage(string message)
        {
            var border = new Border
            {
                Style = (Style)FindResource("AIMessageStyle")
            };

            // Create a StackPanel for better line-by-line handling
            var stackPanel = new StackPanel();

            // Split message into paragraphs for better BiDi handling
            var paragraphs = message.Split(new[] { "\n\n" }, StringSplitOptions.None);

            foreach (var paragraph in paragraphs)
            {
                if (string.IsNullOrWhiteSpace(paragraph)) continue;

                var textBlock = new TextBlock
                {
                    Foreground = new SolidColorBrush(Color.FromRgb(230, 230, 230)),
                    FontSize = 14,
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 22,
                    FontFamily = new FontFamily("Segoe UI, Arial, David, Tahoma"),
                    Margin = new Thickness(0, 0, 0, 8)
                };

                // Detect direction per paragraph
                var direction = GetTextDirection(paragraph);
                textBlock.FlowDirection = direction;
                textBlock.TextAlignment = direction == FlowDirection.RightToLeft ? TextAlignment.Right : TextAlignment.Left;

                // Parse and format the paragraph
                textBlock.Inlines.AddRange(ParseMessageParagraph(paragraph));

                stackPanel.Children.Add(textBlock);
            }

            // Remove margin from last element
            if (stackPanel.Children.Count > 0 && stackPanel.Children[stackPanel.Children.Count - 1] is TextBlock lastBlock)
            {
                lastBlock.Margin = new Thickness(0);
            }

            border.Child = stackPanel;
            MessagePanel.Children.Add(border);
            ScrollToBottom();
        }

        private void AddSystemMessage(string message)
        {
            var border = new Border
            {
                Style = (Style)FindResource("SystemMessageStyle")
            };

            var textBlock = new TextBlock
            {
                Text = message,
                Foreground = new SolidColorBrush(Color.FromRgb(128, 128, 128)),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center
            };

            border.Child = textBlock;
            MessagePanel.Children.Add(border);
            ScrollToBottom();
        }

        private IEnumerable<Inline> ParseMessageParagraph(string paragraph)
        {
            var inlines = new List<Inline>();

            // Split by lines within paragraph
            var lines = paragraph.Split(new[] { "\n", "\r\n" }, StringSplitOptions.None);

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];

                // Handle bullet points with special formatting
                if (line.TrimStart().StartsWith("*") && !line.TrimStart().StartsWith("**"))
                {
                    // Hebrew/English bullet point - replace * with bullet
                    line = line.TrimStart();
                    if (line.StartsWith("* "))
                    {
                        line = "• " + line.Substring(2);
                    }
                    else if (line.StartsWith("*"))
                    {
                        line = "• " + line.Substring(1);
                    }
                    inlines.AddRange(ParseFormattedLine(line));
                }
                else if (line.TrimStart().StartsWith("•") || line.TrimStart().StartsWith("-") ||
                         line.TrimStart().StartsWith("✅") || line.TrimStart().StartsWith("❌") ||
                         line.TrimStart().StartsWith("→") || line.TrimStart().StartsWith("◦"))
                {
                    inlines.AddRange(ParseFormattedLine(line));
                }
                else
                {
                    inlines.AddRange(ParseFormattedLine(line));
                }

                // Add line break except for last line
                if (i < lines.Length - 1)
                {
                    inlines.Add(new LineBreak());
                }
            }

            return inlines;
        }

        private IEnumerable<Inline> ParseFormattedLine(string line)
        {
            var inlines = new List<Inline>();

            // Handle bold (simple **text** detection)
            if (line.Contains("**"))
            {
                var parts = line.Split(new[] { "**" }, StringSplitOptions.None);
                for (int j = 0; j < parts.Length; j++)
                {
                    if (j % 2 == 1) // Odd indices are bold
                    {
                        inlines.Add(new Run(parts[j])
                        {
                            FontWeight = FontWeights.SemiBold,
                            Foreground = new SolidColorBrush(Color.FromRgb(255, 255, 255))
                        });
                    }
                    else if (!string.IsNullOrEmpty(parts[j]))
                    {
                        inlines.Add(new Run(parts[j]));
                    }
                }
            }
            // Handle ID highlighting (ID: number pattern)
            else if (line.Contains("ID:"))
            {
                var idx = line.IndexOf("ID:");
                if (idx > 0)
                {
                    inlines.Add(new Run(line.Substring(0, idx)));
                }

                // Find the ID value
                var remaining = line.Substring(idx);
                var endIdx = remaining.IndexOfAny(new[] { ' ', ',', ')' , '\n' });
                var idPart = endIdx > 0 ? remaining.Substring(0, endIdx) : remaining;
                var afterId = endIdx > 0 ? remaining.Substring(endIdx) : "";

                inlines.Add(new Run(idPart)
                {
                    Foreground = new SolidColorBrush(Color.FromRgb(129, 140, 248)), // Indigo color for IDs
                    FontFamily = new FontFamily("Consolas, Courier New")
                });

                if (!string.IsNullOrEmpty(afterId))
                {
                    inlines.Add(new Run(afterId));
                }
            }
            else
            {
                inlines.Add(new Run(line));
            }

            return inlines;
        }

        private void ScrollToBottom()
        {
            ScrollViewer.ScrollToBottom();
            ScrollViewer.UpdateLayout();
        }

        /// <summary>
        /// Determines the dominant text direction based on the first significant character
        /// </summary>
        private FlowDirection GetTextDirection(string text)
        {
            if (string.IsNullOrEmpty(text)) return FlowDirection.LeftToRight;

            // Skip leading whitespace, punctuation, symbols, and numbers
            foreach (char c in text)
            {
                // Skip whitespace, punctuation, digits, and common symbols
                if (char.IsWhiteSpace(c) || char.IsPunctuation(c) || char.IsDigit(c) ||
                    char.IsSymbol(c) || c == '*' || c == '-' || c == '•' || c == ':' ||
                    c == '(' || c == ')' || c == '[' || c == ']' || c == '/' || c == '\\')
                    continue;

                // Hebrew Unicode range
                if (c >= 0x0590 && c <= 0x05FF)
                    return FlowDirection.RightToLeft;

                // Arabic Unicode range
                if (c >= 0x0600 && c <= 0x06FF)
                    return FlowDirection.RightToLeft;

                // If we find a Latin/other LTR character first
                if (char.IsLetter(c))
                    return FlowDirection.LeftToRight;
            }

            // Default to LTR if no clear direction found
            return FlowDirection.LeftToRight;
        }

        /// <summary>
        /// Detects if the text contains Hebrew characters
        /// </summary>
        private bool ContainsHebrew(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            // Hebrew Unicode range: 0x0590 to 0x05FF
            foreach (char c in text)
            {
                if (c >= 0x0590 && c <= 0x05FF)
                    return true;
            }
            return false;
        }

        private bool _isClosing;

        protected override async void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (_isClosing)
            {
                base.OnClosing(e);
                return;
            }

            _isClosing = true;

            // Unsubscribe from WebSocket events first to prevent callbacks during cleanup
            if (_wsClient != null)
            {
                _wsClient.Connected -= OnWebSocketConnected;
                _wsClient.Disconnected -= OnWebSocketDisconnected;
                _wsClient.MessageReceived -= OnWebSocketMessageReceived;
                _wsClient.Error -= OnWebSocketError;
            }

            // Stop animations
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

            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
        }
    }
}
