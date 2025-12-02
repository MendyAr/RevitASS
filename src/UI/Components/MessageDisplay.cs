using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Structor.UI.Components
{
    /// <summary>
    /// Handles displaying messages in the chat panel with proper BiDi support
    /// </summary>
    public class MessageDisplay
    {
        private readonly StackPanel _messagePanel;
        private readonly ScrollViewer _scrollViewer;
        private readonly Func<string, Style> _styleResolver;

        // Unicode BiDi control characters
        private const char RLM = '\u200F';  // Right-to-Left Mark
        private const char LRM = '\u200E';  // Left-to-Right Mark
        private const char RLI = '\u2067';  // Right-to-Left Isolate
        private const char LRI = '\u2066';  // Left-to-Right Isolate
        private const char PDI = '\u2069';  // Pop Directional Isolate

        public MessageDisplay(StackPanel messagePanel, ScrollViewer scrollViewer, Func<string, Style> styleResolver)
        {
            _messagePanel = messagePanel ?? throw new ArgumentNullException(nameof(messagePanel));
            _scrollViewer = scrollViewer ?? throw new ArgumentNullException(nameof(scrollViewer));
            _styleResolver = styleResolver ?? throw new ArgumentNullException(nameof(styleResolver));
        }

        /// <summary>
        /// Adds a user message to the chat
        /// </summary>
        public void AddUserMessage(string message)
        {
            var border = new Border
            {
                Style = _styleResolver("UserMessageStyle")
            };

            var textBlock = new TextBlock
            {
                Text = ProcessBiDiText(message),
                Foreground = Brushes.White,
                FontSize = 14,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 22,
                FontFamily = new FontFamily("Segoe UI, Arial, David, Tahoma")
            };

            // Set direction based on content
            var direction = TextDirectionHelper.GetTextDirection(message);
            textBlock.FlowDirection = direction;
            textBlock.TextAlignment = direction == FlowDirection.RightToLeft ? TextAlignment.Right : TextAlignment.Left;

            border.Child = textBlock;
            _messagePanel.Children.Add(border);
            ScrollToBottom();
        }

        /// <summary>
        /// Adds a user message with an image attachment
        /// </summary>
        public void AddUserMessageWithImage(string message, BitmapSource image)
        {
            var border = new Border
            {
                Style = _styleResolver("UserMessageStyle")
            };

            var stackPanel = new StackPanel();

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

            if (!string.IsNullOrWhiteSpace(message))
            {
                var textBlock = new TextBlock
                {
                    Text = ProcessBiDiText(message),
                    Foreground = Brushes.White,
                    FontSize = 14,
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 22,
                    FontFamily = new FontFamily("Segoe UI, Arial, David, Tahoma")
                };

                var direction = TextDirectionHelper.GetTextDirection(message);
                textBlock.FlowDirection = direction;
                textBlock.TextAlignment = direction == FlowDirection.RightToLeft ? TextAlignment.Right : TextAlignment.Left;

                stackPanel.Children.Add(textBlock);
            }

            border.Child = stackPanel;
            _messagePanel.Children.Add(border);
            ScrollToBottom();
        }

        /// <summary>
        /// Adds an AI message to the chat with proper BiDi handling
        /// </summary>
        public void AddAIMessage(string message)
        {
            var border = new Border
            {
                Style = _styleResolver("AIMessageStyle")
            };

            var stackPanel = new StackPanel();

            // Split by lines for better control
            var lines = message.Split(new[] { "\n" }, StringSplitOptions.None);

            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    // Add spacing for empty lines
                    stackPanel.Children.Add(new Border { Height = 8 });
                    continue;
                }

                var textBlock = new TextBlock
                {
                    Foreground = new SolidColorBrush(Color.FromRgb(230, 230, 230)),
                    FontSize = 14,
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 22,
                    FontFamily = new FontFamily("Segoe UI, Arial, David, Tahoma"),
                    Margin = new Thickness(0, 0, 0, 4)
                };

                // Detect direction for this line
                var direction = TextDirectionHelper.GetTextDirection(line);
                textBlock.FlowDirection = direction;
                textBlock.TextAlignment = direction == FlowDirection.RightToLeft ? TextAlignment.Right : TextAlignment.Left;

                // Process and add the formatted line
                AddFormattedContent(textBlock, line, direction == FlowDirection.RightToLeft);

                stackPanel.Children.Add(textBlock);
            }

            // Remove margin from last element
            if (stackPanel.Children.Count > 0)
            {
                var lastChild = stackPanel.Children[stackPanel.Children.Count - 1];
                if (lastChild is TextBlock lastBlock)
                {
                    lastBlock.Margin = new Thickness(0);
                }
            }

            border.Child = stackPanel;
            _messagePanel.Children.Add(border);
            ScrollToBottom();
        }

        /// <summary>
        /// Adds formatted content to a TextBlock with proper BiDi isolates
        /// </summary>
        private void AddFormattedContent(TextBlock textBlock, string line, bool isRtl)
        {
            // Process bullet points
            string processedLine = line;
            if (line.TrimStart().StartsWith("*") && !line.TrimStart().StartsWith("**"))
            {
                processedLine = line.TrimStart();
                if (processedLine.StartsWith("* "))
                    processedLine = "• " + processedLine.Substring(2);
                else if (processedLine.StartsWith("*"))
                    processedLine = "• " + processedLine.Substring(1);
            }
            else if (line.TrimStart().StartsWith("-") && line.TrimStart().Length > 1 && line.TrimStart()[1] == ' ')
            {
                processedLine = "• " + line.TrimStart().Substring(2);
            }

            // Parse for IDs and formatting
            var segments = ParseLineSegments(processedLine);

            foreach (var segment in segments)
            {
                Run run;

                if (segment.IsId)
                {
                    // IDs should always be LTR, isolated from surrounding text
                    string idText = isRtl ? $"{LRI}{segment.Text}{PDI}" : segment.Text;
                    run = new Run(idText)
                    {
                        Foreground = new SolidColorBrush(Color.FromRgb(129, 140, 248)),
                        FontFamily = new FontFamily("Consolas, Courier New"),
                        FontSize = 13
                    };
                }
                else if (segment.IsBold)
                {
                    run = new Run(segment.Text)
                    {
                        FontWeight = FontWeights.SemiBold,
                        Foreground = new SolidColorBrush(Color.FromRgb(255, 255, 255))
                    };
                }
                else if (segment.IsNumber && isRtl)
                {
                    // Isolate numbers in RTL context
                    run = new Run($"{LRI}{segment.Text}{PDI}");
                }
                else
                {
                    run = new Run(segment.Text);
                }

                textBlock.Inlines.Add(run);
            }
        }

        /// <summary>
        /// Parses a line into segments (text, IDs, bold, numbers)
        /// </summary>
        private System.Collections.Generic.List<TextSegment> ParseLineSegments(string line)
        {
            var segments = new System.Collections.Generic.List<TextSegment>();

            // Pattern to match: IDs (ID: followed by numbers), bold (**text**), or standalone number sequences
            var pattern = @"(\*\*[^*]+\*\*)|(\bID:\s*\d+)|(\b\d{5,}\b)|([^*]+)";
            var matches = Regex.Matches(line, pattern);

            foreach (Match match in matches)
            {
                string value = match.Value;

                if (string.IsNullOrEmpty(value))
                    continue;

                if (value.StartsWith("**") && value.EndsWith("**") && value.Length > 4)
                {
                    // Bold text
                    segments.Add(new TextSegment
                    {
                        Text = value.Substring(2, value.Length - 4),
                        IsBold = true
                    });
                }
                else if (value.StartsWith("ID:") || Regex.IsMatch(value, @"^ID:\s*\d+"))
                {
                    // ID reference
                    segments.Add(new TextSegment
                    {
                        Text = value,
                        IsId = true
                    });
                }
                else if (Regex.IsMatch(value, @"^\d{5,}$"))
                {
                    // Long number (likely an ID)
                    segments.Add(new TextSegment
                    {
                        Text = value,
                        IsNumber = true
                    });
                }
                else
                {
                    // Regular text
                    segments.Add(new TextSegment
                    {
                        Text = value,
                        IsRegular = true
                    });
                }
            }

            return segments;
        }

        /// <summary>
        /// Process text for BiDi display - isolate LTR content in RTL context
        /// </summary>
        private string ProcessBiDiText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            bool isRtl = TextDirectionHelper.GetTextDirection(text) == FlowDirection.RightToLeft;

            if (!isRtl)
                return text;

            // In RTL context, isolate numbers and IDs
            var result = Regex.Replace(text, @"(\d{4,})", m => $"{LRI}{m.Value}{PDI}");
            result = Regex.Replace(result, @"(ID:\s*\d+)", m => $"{LRI}{m.Value}{PDI}");

            return result;
        }

        /// <summary>
        /// Adds a system message to the chat
        /// </summary>
        public void AddSystemMessage(string message)
        {
            var border = new Border
            {
                Style = _styleResolver("SystemMessageStyle")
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
            _messagePanel.Children.Add(border);
            ScrollToBottom();
        }

        /// <summary>
        /// Scrolls the chat to the bottom
        /// </summary>
        public void ScrollToBottom()
        {
            _scrollViewer.ScrollToBottom();
            _scrollViewer.UpdateLayout();
        }

        /// <summary>
        /// Represents a parsed text segment
        /// </summary>
        private class TextSegment
        {
            public string Text { get; set; }
            public bool IsBold { get; set; }
            public bool IsId { get; set; }
            public bool IsNumber { get; set; }
            public bool IsRegular { get; set; }
        }
    }
}
