using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Structor.Services;

namespace Structor.UI.Components
{
    /// <summary>
    /// Timeline panel showing task execution progress.
    /// Displays steps, their status, and confirmation prompts.
    /// </summary>
    public class TimelinePanel : Border
    {
        #region Private Fields

        private readonly StackPanel _container;
        private readonly TextBlock _titleText;
        private readonly StackPanel _stepsPanel;
        private Border _confirmationPanel;
        private TextBlock _confirmationText;
        private Button _confirmButton;
        private Button _cancelButton;

        private string _currentStepId;

        #endregion

        #region Events

        public event EventHandler<StepConfirmationEventArgs> ConfirmationResponse;

        #endregion

        #region Constructor

        public TimelinePanel()
        {
            // Main container styling
            Background = new SolidColorBrush(Color.FromRgb(23, 23, 23));
            BorderBrush = new SolidColorBrush(Color.FromRgb(38, 38, 38));
            BorderThickness = new Thickness(0, 1, 0, 0);
            Padding = new Thickness(16, 12, 16, 12);
            Visibility = Visibility.Collapsed;

            _container = new StackPanel();

            // Header
            var header = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _titleText = new TextBlock
            {
                Text = "Task Progress",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(250, 250, 250)),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_titleText, 0);
            header.Children.Add(_titleText);

            var collapseButton = new Button
            {
                Content = "−",
                Width = 24,
                Height = 24,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = new SolidColorBrush(Color.FromRgb(113, 113, 122)),
                FontSize = 18,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            collapseButton.Click += (s, e) => Visibility = Visibility.Collapsed;
            Grid.SetColumn(collapseButton, 1);
            header.Children.Add(collapseButton);

            _container.Children.Add(header);

            // Steps panel
            _stepsPanel = new StackPanel { Margin = new Thickness(0, 4, 0, 4) };
            _container.Children.Add(_stepsPanel);

            // Confirmation panel
            _confirmationPanel = CreateConfirmationPanel();
            _container.Children.Add(_confirmationPanel);

            Child = _container;
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Update the timeline with current task status.
        /// </summary>
        public void UpdateStatus(TaskStatusInfo status)
        {
            if (status == null)
            {
                Visibility = Visibility.Collapsed;
                return;
            }

            Visibility = Visibility.Visible;

            // Update title
            if (!string.IsNullOrEmpty(status.PlanSummary))
            {
                _titleText.Text = TruncateText(status.PlanSummary, 50);
            }
            else
            {
                _titleText.Text = "Task Progress";
            }

            // Update steps
            _stepsPanel.Children.Clear();
            foreach (var step in status.Steps)
            {
                _stepsPanel.Children.Add(CreateStepItem(step));
            }

            // Update confirmation panel
            if (status.AwaitingConfirmation && status.PendingStep != null)
            {
                ShowConfirmation(status.PendingStep);
            }
            else
            {
                _confirmationPanel.Visibility = Visibility.Collapsed;
            }
        }

        /// <summary>
        /// Clear the timeline.
        /// </summary>
        public void Clear()
        {
            _stepsPanel.Children.Clear();
            _confirmationPanel.Visibility = Visibility.Collapsed;
            Visibility = Visibility.Collapsed;
        }

        #endregion

        #region Private Methods

        private Border CreateConfirmationPanel()
        {
            var panel = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(31, 31, 31)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(99, 102, 241)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(0, 8, 0, 0),
                Visibility = Visibility.Collapsed
            };

            var content = new StackPanel();

            _confirmationText = new TextBlock
            {
                Text = "Confirm this action?",
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(250, 250, 250)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            };
            content.Children.Add(_confirmationText);

            var buttonPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            _cancelButton = CreateButton("Cancel", Color.FromRgb(113, 113, 122));
            _cancelButton.Click += (s, e) => OnConfirmationResponse(false);
            buttonPanel.Children.Add(_cancelButton);

            _confirmButton = CreateButton("Confirm", Color.FromRgb(99, 102, 241));
            _confirmButton.Margin = new Thickness(8, 0, 0, 0);
            _confirmButton.Click += (s, e) => OnConfirmationResponse(true);
            buttonPanel.Children.Add(_confirmButton);

            content.Children.Add(buttonPanel);
            panel.Child = content;

            return panel;
        }

        private Button CreateButton(string text, Color bgColor)
        {
            return new Button
            {
                Content = text,
                Padding = new Thickness(16, 6, 16, 6),
                Background = new SolidColorBrush(bgColor),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Cursor = System.Windows.Input.Cursors.Hand
            };
        }

        private UIElement CreateStepItem(StepInfo step)
        {
            var container = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            container.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            container.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            container.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Status indicator
            var indicator = new Ellipse
            {
                Width = 10,
                Height = 10,
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            switch (step.Status)
            {
                case "completed":
                    indicator.Fill = new SolidColorBrush(Color.FromRgb(34, 197, 94)); // Green
                    break;
                case "running":
                case "awaiting_tool":
                    indicator.Fill = new SolidColorBrush(Color.FromRgb(99, 102, 241)); // Blue
                    break;
                case "awaiting_confirmation":
                    indicator.Fill = new SolidColorBrush(Color.FromRgb(251, 191, 36)); // Yellow
                    break;
                case "failed":
                    indicator.Fill = new SolidColorBrush(Color.FromRgb(239, 68, 68)); // Red
                    break;
                case "skipped":
                    indicator.Fill = new SolidColorBrush(Color.FromRgb(113, 113, 122)); // Gray
                    break;
                default:
                    indicator.Fill = new SolidColorBrush(Color.FromRgb(63, 63, 70)); // Dark gray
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

        private void ShowConfirmation(StepInfo step)
        {
            _currentStepId = step.Id;

            string message = "Proceed with this action?";
            if (!string.IsNullOrEmpty(step.ToolName))
            {
                message = $"Execute {step.ToolName}?";
            }

            _confirmationText.Text = message;
            _confirmationPanel.Visibility = Visibility.Visible;
        }

        private void OnConfirmationResponse(bool confirmed)
        {
            _confirmationPanel.Visibility = Visibility.Collapsed;
            ConfirmationResponse?.Invoke(this, new StepConfirmationEventArgs
            {
                StepId = _currentStepId,
                Confirmed = confirmed
            });
        }

        private string FormatAgentName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "Unknown";

            // Remove "Agent" suffix and add spaces before capitals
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
    }

    #region Event Args

    public class StepConfirmationEventArgs : EventArgs
    {
        public string StepId { get; set; }
        public bool Confirmed { get; set; }
    }

    #endregion
}

