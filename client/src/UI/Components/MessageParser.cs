using System;
using System.Collections.Generic;
using System.Windows.Documents;
using System.Windows.Media;

namespace Structor.UI.Components
{
    /// <summary>
    /// Parses message text and applies formatting (bold, IDs, etc.)
    /// </summary>
    public static class MessageParser
    {
        /// <summary>
        /// Parses a paragraph and returns formatted inlines
        /// </summary>
        public static IEnumerable<Inline> ParseMessageParagraph(string paragraph)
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

        /// <summary>
        /// Parses a single line and applies formatting
        /// </summary>
        public static IEnumerable<Inline> ParseFormattedLine(string line)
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
                            FontWeight = System.Windows.FontWeights.SemiBold,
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
                var endIdx = remaining.IndexOfAny(new[] { ' ', ',', ')', '\n' });
                var idPart = endIdx > 0 ? remaining.Substring(0, endIdx) : remaining;
                var afterId = endIdx > 0 ? remaining.Substring(endIdx) : "";

                inlines.Add(new Run(idPart)
                {
                    Foreground = new SolidColorBrush(Color.FromRgb(129, 140, 248)), // Indigo color for IDs
                    FontFamily = new System.Windows.Media.FontFamily("Consolas, Courier New")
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
    }
}
