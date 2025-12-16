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
    /// Handles displaying messages in the chat panel with proper BiDi support for Hebrew/English
    /// </summary>
    public class MessageDisplay
    {
        private readonly StackPanel _messagePanel;
        private readonly ScrollViewer _scrollViewer;
        private readonly Func<string, Style> _styleResolver;

        // Premium fonts for better rendering
        private static readonly FontFamily PrimaryFont = new FontFamily("Segoe UI Variable Display, Segoe UI, Arial, David, Tahoma");
        private static readonly FontFamily MonoFont = new FontFamily("Cascadia Code, Consolas, Courier New");

        // Premium colors
        private static readonly SolidColorBrush TextPrimary = new SolidColorBrush(Color.FromRgb(250, 250, 250));
        private static readonly SolidColorBrush TextSecondary = new SolidColorBrush(Color.FromRgb(161, 161, 170));
        private static readonly SolidColorBrush AccentColor = new SolidColorBrush(Color.FromRgb(129, 140, 248));
        private static readonly SolidColorBrush BoldColor = new SolidColorBrush(Color.FromRgb(255, 255, 255));

        // Unicode BiDi control characters
        private const char LRI = '\u2066';  // Left-to-Right Isolate
        private const char RLI = '\u2067';  // Right-to-Left Isolate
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
            var border = new Border { Style = _styleResolver("UserMessageStyle") };
            var direction = TextDirectionHelper.GetTextDirection(message);

            var textBlock = new TextBlock
            {
                Text = ProcessBiDiText(message, direction == FlowDirection.RightToLeft),
                Foreground = Brushes.White,
                FontSize = 15,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 24,
                FontFamily = PrimaryFont,
                FlowDirection = direction,
                TextAlignment = direction == FlowDirection.RightToLeft ? TextAlignment.Right : TextAlignment.Left
            };

            border.Child = textBlock;
            _messagePanel.Children.Add(border);
            ScrollToBottom();
        }

        /// <summary>
        /// Adds a user message with an image attachment
        /// </summary>
        public void AddUserMessageWithImage(string message, BitmapSource image)
        {
            var border = new Border { Style = _styleResolver("UserMessageStyle") };
            var stackPanel = new StackPanel();

            if (image != null)
            {
                var imageBorder = new Border
                {
                    CornerRadius = new CornerRadius(12),
                    Margin = new Thickness(0, 0, 0, 10),
                    MaxWidth = 300,
                    MaxHeight = 220,
                    ClipToBounds = true
                };

                imageBorder.Child = new Image { Source = image, Stretch = Stretch.Uniform };
                stackPanel.Children.Add(imageBorder);
            }

            if (!string.IsNullOrWhiteSpace(message))
            {
                var direction = TextDirectionHelper.GetTextDirection(message);
                var textBlock = new TextBlock
                {
                    Text = ProcessBiDiText(message, direction == FlowDirection.RightToLeft),
                    Foreground = Brushes.White,
                    FontSize = 15,
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 24,
                    FontFamily = PrimaryFont,
                    FlowDirection = direction,
                    TextAlignment = direction == FlowDirection.RightToLeft ? TextAlignment.Right : TextAlignment.Left
                };
                stackPanel.Children.Add(textBlock);
            }

            border.Child = stackPanel;
            _messagePanel.Children.Add(border);
            ScrollToBottom();
        }

        /// <summary>
        /// Filters out THOUGHT blocks from AI responses (defense in depth - server should filter first)
        /// </summary>
        private string FilterThoughtBlocks(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            // Remove complete THOUGHT blocks (multi-line)
            text = Regex.Replace(text, @"THOUGHT[\s\S]*?(?=\n\n[A-Z]|\n\n\*|\n\n-|\n\n\d|$)", "",
                RegexOptions.IgnoreCase);

            // Remove standalone THOUGHT: lines
            text = Regex.Replace(text, @"^\s*THOUGHT:.*$", "",
                RegexOptions.IgnoreCase | RegexOptions.Multiline);

            // Clean up extra whitespace
            text = Regex.Replace(text, @"\n{3,}", "\n\n");

            return text.Trim();
        }

        /// <summary>
        /// Adds an AI message to the chat with proper BiDi handling
        /// </summary>
        public void AddAIMessage(string message)
        {
            // Filter out THOUGHT blocks before displaying (defense in depth)
            message = FilterThoughtBlocks(message);

            if (string.IsNullOrWhiteSpace(message))
                return;

            var border = new Border { Style = _styleResolver("AIMessageStyle") };
            var stackPanel = new StackPanel();

            var lines = message.Split(new[] { "\n" }, StringSplitOptions.None);

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];

                if (string.IsNullOrWhiteSpace(line))
                {
                    stackPanel.Children.Add(new Border { Height = 10 });
                    continue;
                }

                var direction = TextDirectionHelper.GetTextDirection(line);
                bool isRtl = direction == FlowDirection.RightToLeft;

                var textBlock = new TextBlock
                {
                    Foreground = TextPrimary,
                    FontSize = 15,
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 24,
                    FontFamily = PrimaryFont,
                    FlowDirection = direction,
                    TextAlignment = isRtl ? TextAlignment.Right : TextAlignment.Left,
                    Margin = new Thickness(0, 0, 0, i < lines.Length - 1 ? 6 : 0)
                };

                AddFormattedContent(textBlock, line, isRtl);
                stackPanel.Children.Add(textBlock);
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
            string bulletPrefix = "";

            if (line.TrimStart().StartsWith("* ") && !line.TrimStart().StartsWith("**"))
            {
                bulletPrefix = "  •  ";
                processedLine = line.TrimStart().Substring(2);
            }
            else if (line.TrimStart().StartsWith("- "))
            {
                bulletPrefix = "  •  ";
                processedLine = line.TrimStart().Substring(2);
            }
            else if (Regex.IsMatch(line.TrimStart(), @"^\d+\.\s"))
            {
                var match = Regex.Match(line.TrimStart(), @"^(\d+\.)\s(.*)$");
                if (match.Success)
                {
                    bulletPrefix = $"  {match.Groups[1].Value}  ";
                    processedLine = match.Groups[2].Value;
                }
            }

            if (!string.IsNullOrEmpty(bulletPrefix))
            {
                textBlock.Inlines.Add(new Run(bulletPrefix) { Foreground = AccentColor });
            }

            // Parse for formatting
            var segments = ParseLineSegments(processedLine);

            foreach (var segment in segments)
            {
                Run run;

                if (segment.IsId)
                {
                    // IDs always LTR, isolated in RTL context
                    string text = isRtl ? $"{LRI}{segment.Text}{PDI}" : segment.Text;
                    run = new Run(text)
                    {
                        Foreground = AccentColor,
                        FontFamily = MonoFont,
                        FontSize = 14
                    };
                }
                else if (segment.IsBold)
                {
                    run = new Run(segment.Text)
                    {
                        FontWeight = FontWeights.SemiBold,
                        Foreground = BoldColor
                    };
                }
                else if (segment.IsNumber && isRtl)
                {
                    // Isolate numbers in RTL
                    run = new Run($"{LRI}{segment.Text}{PDI}") { Foreground = TextPrimary };
                }
                else if (segment.IsCode)
                {
                    run = new Run(segment.Text)
                    {
                        FontFamily = MonoFont,
                        Foreground = AccentColor,
                        FontSize = 14
                    };
                }
                else
                {
                    run = new Run(segment.Text) { Foreground = TextPrimary };
                }

                textBlock.Inlines.Add(run);
            }
        }

        /// <summary>
        /// Parses a line into segments (text, IDs, bold, numbers, code)
        /// </summary>
        private System.Collections.Generic.List<TextSegment> ParseLineSegments(string line)
        {
            var segments = new System.Collections.Generic.List<TextSegment>();

            // Pattern: bold (**text**), inline code (`code`), IDs, long numbers, or regular text
            var pattern = @"(\*\*[^*]+\*\*)|(`[^`]+`)|(\bID:\s*\d+)|(\b\d{5,}\b)|([^*`]+)";
            var matches = Regex.Matches(line, pattern);

            foreach (Match match in matches)
            {
                string value = match.Value;
                if (string.IsNullOrEmpty(value)) continue;

                if (value.StartsWith("**") && value.EndsWith("**") && value.Length > 4)
                {
                    segments.Add(new TextSegment { Text = value.Substring(2, value.Length - 4), IsBold = true });
                }
                else if (value.StartsWith("`") && value.EndsWith("`") && value.Length > 2)
                {
                    segments.Add(new TextSegment { Text = value.Substring(1, value.Length - 2), IsCode = true });
                }
                else if (value.StartsWith("ID:") || Regex.IsMatch(value, @"^ID:\s*\d+"))
                {
                    segments.Add(new TextSegment { Text = value, IsId = true });
                }
                else if (Regex.IsMatch(value, @"^\d{5,}$"))
                {
                    segments.Add(new TextSegment { Text = value, IsNumber = true });
                }
                else
                {
                    segments.Add(new TextSegment { Text = value, IsRegular = true });
                }
            }

            return segments;
        }

        /// <summary>
        /// Process text for BiDi display
        /// </summary>
        private string ProcessBiDiText(string text, bool isRtl)
        {
            if (string.IsNullOrEmpty(text) || !isRtl)
                return text;

            // Isolate numbers and IDs in RTL context
            var result = Regex.Replace(text, @"(\d{4,})", m => $"{LRI}{m.Value}{PDI}");
            result = Regex.Replace(result, @"(ID:\s*\d+)", m => $"{LRI}{m.Value}{PDI}");

            return result;
        }

        /// <summary>
        /// Adds a system message to the chat
        /// </summary>
        public void AddSystemMessage(string message)
        {
            var border = new Border { Style = _styleResolver("SystemMessageStyle") };

            var textBlock = new TextBlock
            {
                Text = message,
                Foreground = TextSecondary,
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                FontFamily = PrimaryFont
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
            _scrollViewer.Dispatcher.BeginInvoke(new Action(() =>
            {
                _scrollViewer.ScrollToEnd();
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        private class TextSegment
        {
            public string Text { get; set; }
            public bool IsBold { get; set; }
            public bool IsId { get; set; }
            public bool IsNumber { get; set; }
            public bool IsCode { get; set; }
            public bool IsRegular { get; set; }
        }
    }
}
