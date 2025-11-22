using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace RevitGeminiChat
{
    public partial class ChatWindow : Window
    {
        private readonly RevitContextProvider _contextProvider;
        private readonly List<ConversationMessage> _conversationHistory;
        private string _systemPrompt;

        public ChatWindow(RevitContextProvider contextProvider)
        {
            InitializeComponent();

            _contextProvider = contextProvider ?? throw new ArgumentNullException(nameof(contextProvider));
            _conversationHistory = new List<ConversationMessage>();

            // Build system prompt with project context
            BuildSystemPrompt();

            // Add welcome message
            AddSystemMessage("Welcome to Revit AI Assistant!");
            AddSystemMessage("Powered by Google Gemini 3 Pro Preview");
            AddSystemMessage("I can see your project context. Try asking:\n" +
                           "• How many walls are in the project?\n" +
                           "• What levels do we have?\n" +
                           "• Give me a summary of the project");

            // Focus on input box
            TxtInput.Focus();
        }

        private void BuildSystemPrompt()
        {
            // Get project context
            string projectContext = _contextProvider.GetProjectContext();

            // Build comprehensive system prompt
            _systemPrompt = $@"You are an AI assistant integrated into Autodesk Revit 2026.
You are helping the user work with their BIM (Building Information Modeling) project.

IMPORTANT INSTRUCTIONS:
- You have access to the current project context below
- Answer questions based on this context
- Be concise and helpful
- When asked about counts or statistics, refer to the context data
- You can suggest workflows and best practices for Revit
- If asked to perform actions, explain what would need to be done (actions not yet implemented)
- Format your responses clearly with bullet points when appropriate
- Use proper spacing and line breaks for readability

{projectContext}

Remember: You are an expert Revit assistant with full visibility into the project data shown above.";
        }

        private async void BtnSend_Click(object sender, RoutedEventArgs e)
        {
            await SendMessage();
        }

        private async void TxtInput_KeyDown(object sender, KeyEventArgs e)
        {
            // Send message when Enter is pressed (without Shift)
            if (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                e.Handled = true;
                await SendMessage();
            }
        }

        private async System.Threading.Tasks.Task SendMessage()
        {
            string userText = TxtInput.Text.Trim();

            // Don't send empty messages
            if (string.IsNullOrWhiteSpace(userText))
                return;

            // Add user message bubble
            AddUserMessage(userText);
            TxtInput.Clear();

            // Get current selection context (refreshed on each message)
            string selectionContext = _contextProvider.GetSelectedElementsContext();

            // Build dynamic system prompt with current selection
            string currentSystemPrompt = _systemPrompt;
            if (!string.IsNullOrEmpty(selectionContext))
            {
                currentSystemPrompt += "\n\n" + selectionContext +
                    "\nNOTE: The user has selected specific elements. When answering, prioritize information about these selected elements.";
            }

            // Add to conversation history
            _conversationHistory.Add(new ConversationMessage("user", userText));

            // Show thinking indicator
            var thinkingBorder = AddThinkingIndicator();

            try
            {
                // Function calling loop - keep calling until we get a text response
                int maxIterations = 5; // Prevent infinite loops
                int iteration = 0;

                while (iteration < maxIterations)
                {
                    iteration++;

                    // Send to Gemini API with full context and history
                    GeminiResponse response = await GeminiService.SendMessageWithHistoryAsync(
                        currentSystemPrompt,
                        _conversationHistory
                    );

                    if (response.Type == ResponseType.FunctionCall)
                    {
                        // Execute the function call
                        string functionResult = ExecuteFunction(response.FunctionName, response.FunctionArguments);

                        // Add function call to history (model's response)
                        _conversationHistory.Add(new ConversationMessage("model", new object[]
                        {
                            new
                            {
                                functionCall = new
                                {
                                    name = response.FunctionName,
                                    args = Newtonsoft.Json.Linq.JObject.Parse(response.FunctionArguments)
                                }
                            }
                        }));

                        // Add function response to history
                        _conversationHistory.Add(ConversationMessage.CreateFunctionResponse(
                            response.FunctionName,
                            functionResult
                        ));

                        // Continue loop to get AI's interpretation of the function result
                        continue;
                    }
                    else if (response.Type == ResponseType.Text)
                    {
                        // Got final text response - add to history and display
                        _conversationHistory.Add(new ConversationMessage("model", response.Text));

                        // Remove thinking indicator
                        MessagePanel.Children.Remove(thinkingBorder);

                        // Add AI response bubble
                        AddAIMessage(response.Text);
                        break;
                    }
                    else if (response.Type == ResponseType.Error)
                    {
                        // Error occurred
                        MessagePanel.Children.Remove(thinkingBorder);
                        AddSystemMessage($"Error: {response.Text}");
                        break;
                    }
                }

                if (iteration >= maxIterations)
                {
                    MessagePanel.Children.Remove(thinkingBorder);
                    AddSystemMessage("Error: Maximum function call iterations reached.");
                }
            }
            catch (Exception ex)
            {
                // Remove thinking indicator
                MessagePanel.Children.Remove(thinkingBorder);

                // Show error
                AddSystemMessage($"Error: {ex.Message}");
            }

            // Focus back to input
            TxtInput.Focus();
        }

        /// <summary>
        /// Executes a function call from Gemini and returns the result
        /// </summary>
        private string ExecuteFunction(string functionName, string argumentsJson)
        {
            try
            {
                var args = Newtonsoft.Json.Linq.JObject.Parse(argumentsJson);

                switch (functionName)
                {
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
                TextWrapping = TextWrapping.Wrap
            };

            border.Child = textBlock;
            MessagePanel.Children.Add(border);
            ScrollToBottom();
        }

        private void AddAIMessage(string message)
        {
            var border = new Border
            {
                Style = (Style)FindResource("AIMessageStyle")
            };

            var textBlock = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.FromRgb(224, 224, 224)),
                FontSize = 14,
                TextWrapping = TextWrapping.Wrap
            };

            // Parse and format the message (handle markdown-like formatting)
            textBlock.Inlines.AddRange(ParseMessage(message));

            border.Child = textBlock;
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
                Foreground = new SolidColorBrush(Color.FromRgb(176, 176, 176)),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center
            };

            border.Child = textBlock;
            MessagePanel.Children.Add(border);
            ScrollToBottom();
        }

        private Border AddThinkingIndicator()
        {
            var border = new Border
            {
                Style = (Style)FindResource("AIMessageStyle"),
                Opacity = 0.7
            };

            var textBlock = new TextBlock
            {
                Text = "Gemini is thinking...",
                Foreground = new SolidColorBrush(Color.FromRgb(176, 176, 176)),
                FontSize = 14,
                FontStyle = FontStyles.Italic
            };

            border.Child = textBlock;
            MessagePanel.Children.Add(border);
            ScrollToBottom();

            return border;
        }

        private System.Collections.Generic.IEnumerable<Inline> ParseMessage(string message)
        {
            var inlines = new List<Inline>();

            // Split by lines
            var lines = message.Split(new[] { "\n", "\r\n" }, StringSplitOptions.None);

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];

                // Handle bullet points
                if (line.TrimStart().StartsWith("•") || line.TrimStart().StartsWith("-"))
                {
                    inlines.Add(new Run(line)
                    {
                        FontWeight = FontWeights.Normal
                    });
                }
                // Handle bold (simple **text** detection)
                else if (line.Contains("**"))
                {
                    var parts = line.Split(new[] { "**" }, StringSplitOptions.None);
                    for (int j = 0; j < parts.Length; j++)
                    {
                        if (j % 2 == 1) // Odd indices are bold
                        {
                            inlines.Add(new Run(parts[j]) { FontWeight = FontWeights.Bold });
                        }
                        else
                        {
                            inlines.Add(new Run(parts[j]));
                        }
                    }
                }
                else
                {
                    inlines.Add(new Run(line));
                }

                // Add line break except for last line
                if (i < lines.Length - 1)
                {
                    inlines.Add(new LineBreak());
                }
            }

            return inlines;
        }

        private void ScrollToBottom()
        {
            ScrollViewer.ScrollToBottom();
            ScrollViewer.UpdateLayout();
        }
    }
}
