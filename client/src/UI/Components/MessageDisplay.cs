using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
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

        // Modern color palette - matches updated UI
        private static readonly SolidColorBrush TextPrimary = new SolidColorBrush(Color.FromRgb(250, 250, 250));
        private static readonly SolidColorBrush TextSecondary = new SolidColorBrush(Color.FromRgb(161, 161, 170));
        private static readonly SolidColorBrush AccentColor = new SolidColorBrush(Color.FromRgb(139, 92, 246)); // #8B5CF6 - Purple
        private static readonly SolidColorBrush AccentPink = new SolidColorBrush(Color.FromRgb(236, 72, 153)); // #EC4899 - Pink
        private static readonly SolidColorBrush BoldColor = new SolidColorBrush(Color.FromRgb(255, 255, 255));
        private static readonly SolidColorBrush CodeBgColor = new SolidColorBrush(Color.FromRgb(31, 31, 35)); // #1F1F23

        // Feedback button colors
        private static readonly SolidColorBrush FeedbackButtonBg = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)); // Transparent
        private static readonly SolidColorBrush FeedbackPositiveColor = new SolidColorBrush(Color.FromRgb(16, 185, 129)); // #10B981 - Green
        private static readonly SolidColorBrush FeedbackNegativeColor = new SolidColorBrush(Color.FromRgb(245, 158, 11)); // #F59E0B - Amber

        // Unicode BiDi control characters
        private const char LRI = '\u2066';  // Left-to-Right Isolate
        private const char RLI = '\u2067';  // Right-to-Left Isolate
        private const char PDI = '\u2069';  // Pop Directional Isolate

        /// <summary>
        /// Event fired when user clicks feedback button. Args: (messageContent, isPositive)
        /// </summary>
        public event Action<string, bool> FeedbackRequested;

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
            bool isRtl = TextDirectionHelper.ContainsRTL(message);
            var direction = isRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

            // Set FlowDirection on border for proper RTL layout
            border.FlowDirection = direction;

            var textBlock = new TextBlock
            {
                Text = ProcessBiDiText(message, isRtl),
                Foreground = Brushes.White,
                FontSize = 15,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 24,
                FontFamily = PrimaryFont,
                FlowDirection = direction,
                TextAlignment = isRtl ? TextAlignment.Right : TextAlignment.Left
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

            // Determine RTL based on message content
            bool isRtl = !string.IsNullOrWhiteSpace(message) && TextDirectionHelper.ContainsRTL(message);
            var direction = isRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

            // Set FlowDirection on border for proper RTL layout
            border.FlowDirection = direction;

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
                var textBlock = new TextBlock
                {
                    Text = ProcessBiDiText(message, isRtl),
                    Foreground = Brushes.White,
                    FontSize = 15,
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 24,
                    FontFamily = PrimaryFont,
                    FlowDirection = direction,
                    TextAlignment = isRtl ? TextAlignment.Right : TextAlignment.Left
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

            // Determine overall message direction based on whether it contains RTL text
            bool messageIsRtl = TextDirectionHelper.ContainsRTL(message);
            var messageDirection = messageIsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

            var border = new Border { Style = _styleResolver("AIMessageStyle") };

            // Set FlowDirection on the border for proper RTL layout
            border.FlowDirection = messageDirection;

            var outerPanel = new StackPanel();

            // Content panel for the message text
            var contentPanel = new StackPanel();
            var lines = message.Split(new[] { "\n" }, StringSplitOptions.None);

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];

                if (string.IsNullOrWhiteSpace(line))
                {
                    contentPanel.Children.Add(new Border { Height = 10 });
                    continue;
                }

                // For individual lines, detect direction (handles mixed content)
                var lineDirection = TextDirectionHelper.GetTextDirection(line);
                bool lineIsRtl = lineDirection == FlowDirection.RightToLeft;

                var textBlock = new TextBlock
                {
                    Foreground = TextPrimary,
                    FontSize = 15,
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 24,
                    FontFamily = PrimaryFont,
                    FlowDirection = lineDirection,
                    TextAlignment = lineIsRtl ? TextAlignment.Right : TextAlignment.Left,
                    Margin = new Thickness(0, 0, 0, i < lines.Length - 1 ? 6 : 0)
                };

                AddFormattedContent(textBlock, line, lineIsRtl);
                contentPanel.Children.Add(textBlock);
            }

            outerPanel.Children.Add(contentPanel);

            // Add feedback buttons panel - should follow message direction
            var feedbackPanel = CreateFeedbackPanel(message);
            // For RTL messages, feedback should be on the left
            feedbackPanel.HorizontalAlignment = messageIsRtl ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            outerPanel.Children.Add(feedbackPanel);

            border.Child = outerPanel;
            _messagePanel.Children.Add(border);
            ScrollToBottom();
        }

        /// <summary>
        /// Creates the feedback buttons panel for AI messages
        /// </summary>
        private StackPanel CreateFeedbackPanel(string messageContent)
        {
            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };

            // Label
            var label = new TextBlock
            {
                Text = "Was this helpful?",
                Foreground = TextSecondary,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            panel.Children.Add(label);

            // Thumbs up button
            var thumbsUpBtn = CreateFeedbackButton("👍", true, messageContent);
            panel.Children.Add(thumbsUpBtn);

            // Thumbs down button
            var thumbsDownBtn = CreateFeedbackButton("👎", false, messageContent);
            panel.Children.Add(thumbsDownBtn);

            return panel;
        }

        /// <summary>
        /// Creates a single feedback button
        /// </summary>
        private Button CreateFeedbackButton(string emoji, bool isPositive, string messageContent)
        {
            // Create a border to act as the button background with rounded corners
            var border = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(39, 39, 42)), // #27272A - dark gray
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 4, 8, 4)
            };

            var textBlock = new TextBlock
            {
                Text = emoji,
                FontSize = 16,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            border.Child = textBlock;

            var button = new Button
            {
                Content = border,
                Padding = new Thickness(0),
                Margin = new Thickness(4, 0, 0, 0),
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Tag = new FeedbackButtonData { MessageContent = messageContent, IsPositive = isPositive }
            };

            // Remove focus visual
            button.Resources.Add(SystemParameters.FocusVisualStyleKey, null);

            // Create a simple control template to remove default button chrome
            var template = new ControlTemplate(typeof(Button));
            var contentPresenter = new FrameworkElementFactory(typeof(ContentPresenter));
            contentPresenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            contentPresenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            template.VisualTree = contentPresenter;
            button.Template = template;

            // Store border reference for hover effects
            var hoverColor = isPositive ? FeedbackPositiveColor : FeedbackNegativeColor;
            var normalBg = new SolidColorBrush(Color.FromRgb(39, 39, 42));
            var hoverBg = isPositive
                ? new SolidColorBrush(Color.FromRgb(16, 185, 129)) // Green
                : new SolidColorBrush(Color.FromRgb(245, 158, 11)); // Amber

            button.MouseEnter += (s, e) =>
            {
                if (button.Tag is FeedbackButtonData d && !d.IsClicked)
                {
                    border.Background = hoverBg;
                }
            };

            button.MouseLeave += (s, e) =>
            {
                if (button.Tag is FeedbackButtonData d && !d.IsClicked)
                {
                    border.Background = normalBg;
                }
            };

            button.Click += (s, e) => HandleFeedbackClick(button, border, textBlock, isPositive);

            return button;
        }

        /// <summary>
        /// Handles feedback button click
        /// </summary>
        private void HandleFeedbackClick(Button button, Border border, TextBlock textBlock, bool isPositive)
        {
            if (button.Tag is FeedbackButtonData data)
            {
                // Mark as clicked and update visual state
                data.IsClicked = true;
                textBlock.Text = "✓";
                border.Background = isPositive ? FeedbackPositiveColor : FeedbackNegativeColor;
                button.IsEnabled = false;

                // Disable sibling button
                if (button.Parent is StackPanel panel)
                {
                    foreach (var child in panel.Children)
                    {
                        if (child is Button siblingBtn && siblingBtn != button)
                        {
                            siblingBtn.IsEnabled = false;
                            siblingBtn.Opacity = 0.4;
                        }
                    }
                }

                // Fire event
                FeedbackRequested?.Invoke(data.MessageContent, data.IsPositive);
            }
        }

        /// <summary>
        /// Data stored in feedback button Tag
        /// </summary>
        private class FeedbackButtonData
        {
            public string MessageContent { get; set; }
            public bool IsPositive { get; set; }
            public bool IsClicked { get; set; }
        }

        /// <summary>
        /// Adds formatted content to a TextBlock with proper BiDi isolates
        /// </summary>
        private void AddFormattedContent(TextBlock textBlock, string line, bool isRtl)
        {
            // Strip markdown header markers from anywhere in the line (generic cleanup)
            string processedLine = StripMarkdownHeaders(line.TrimStart());
            string bulletPrefix = "";

            // Step 1: Extract bullet/number prefix FIRST (before header detection)
            if (processedLine.StartsWith("* ") && !processedLine.StartsWith("**"))
            {
                bulletPrefix = "  •  ";
                processedLine = processedLine.Substring(2);
            }
            else if (processedLine.StartsWith("- "))
            {
                bulletPrefix = "  •  ";
                processedLine = processedLine.Substring(2);
            }
            else if (Regex.IsMatch(processedLine, @"^\d+\.\s"))
            {
                var match = Regex.Match(processedLine, @"^(\d+\.)\s(.*)$");
                if (match.Success)
                {
                    bulletPrefix = $"  {match.Groups[1].Value}  ";
                    processedLine = match.Groups[2].Value;
                }
            }

            // Step 2: Now check for markdown headers in the remaining content
            // This handles both "### Title" and "1. ### Title" patterns
            bool isHeader = false;
            int headerLevel = 0;
            processedLine = processedLine.TrimStart();

            if (processedLine.StartsWith("### "))
            {
                var content = processedLine.Substring(4);
                if (IsLikelyHeader(content))
                {
                    processedLine = content;
                    isHeader = true;
                    headerLevel = 3;
                }
            }
            else if (processedLine.StartsWith("## "))
            {
                var content = processedLine.Substring(3);
                if (IsLikelyHeader(content))
                {
                    processedLine = content;
                    isHeader = true;
                    headerLevel = 2;
                }
            }
            else if (processedLine.StartsWith("# "))
            {
                var content = processedLine.Substring(2);
                if (IsLikelyHeader(content))
                {
                    processedLine = content;
                    isHeader = true;
                    headerLevel = 1;
                }
            }

            // Step 3: Render with appropriate styling
            if (isHeader)
            {
                // Add bullet prefix if present (for "1. ### Title" style)
                if (!string.IsNullOrEmpty(bulletPrefix))
                {
                    textBlock.Inlines.Add(new Run(bulletPrefix) { Foreground = AccentColor });
                }

                var headerRun = new Run(processedLine)
                {
                    FontWeight = FontWeights.Bold,
                    Foreground = AccentPink,
                    FontSize = headerLevel == 1 ? 18 : (headerLevel == 2 ? 16 : 15)
                };
                textBlock.Inlines.Add(headerRun);
                textBlock.Margin = new Thickness(0, 8, 0, 4);
                return;
            }

            // Regular content with bullet prefix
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
        /// Strips markdown header markers (###, ##, #) from anywhere in the text.
        /// Handles patterns like "### Title", "1. ### Title", "Title ###" etc.
        /// </summary>
        private string StripMarkdownHeaders(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            // Remove ### ## # patterns followed by space (standard markdown headers)
            // Also handles them appearing after bullet numbers like "1. ### Title"
            text = Regex.Replace(text, @"###\s+", "");
            text = Regex.Replace(text, @"##\s+", "");
            text = Regex.Replace(text, @"(?<![#])#\s+(?![#])", ""); // Single # not part of ## or ###

            // Remove trailing ### ## # (sometimes appears at end in RTL contexts)
            text = Regex.Replace(text, @"\s+###$", "");
            text = Regex.Replace(text, @"\s+##$", "");
            text = Regex.Replace(text, @"\s+#$", "");

            return text.Trim();
        }

        /// <summary>
        /// Determines if text after # looks like a markdown header vs innocent # usage.
        /// Headers: "1. Title", "Summary", "Overview", "נתונים כלליים" (title-like)
        /// NOT headers: "of walls", "items" (using # as "number of")
        /// </summary>
        private bool IsLikelyHeader(string textAfterHash)
        {
            if (string.IsNullOrWhiteSpace(textAfterHash))
                return false;

            var trimmed = textAfterHash.Trim();

            // Pattern 1: Starts with number and period (e.g., "1. Title", "2. פתחים")
            if (Regex.IsMatch(trimmed, @"^\d+\."))
                return true;

            // Pattern 2: Starts with capital letter (English title)
            if (trimmed.Length > 0 && char.IsUpper(trimmed[0]))
                return true;

            // Pattern 3: Starts with Hebrew letter (Hebrew title)
            if (trimmed.Length > 0 && trimmed[0] >= 0x0590 && trimmed[0] <= 0x05FF)
                return true;

            // Pattern 4: Short text (likely a title, not a sentence with "# of")
            // But exclude common "# of" patterns
            var lowerTrimmed = trimmed.ToLower();
            if (lowerTrimmed.StartsWith("of ") || lowerTrimmed.StartsWith("items") ||
                lowerTrimmed.StartsWith("elements") || lowerTrimmed.StartsWith("walls") ||
                lowerTrimmed.StartsWith("floors") || lowerTrimmed.StartsWith("doors"))
                return false;

            // If it's short (< 50 chars) and doesn't look like "# of X", treat as header
            if (trimmed.Length < 50)
                return true;

            return false;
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
