using System.Windows;

namespace Structor.UI.Components
{
    /// <summary>
    /// Helper class for detecting text direction (RTL/LTR) based on content
    /// </summary>
    public static class TextDirectionHelper
    {
        /// <summary>
        /// Determines the dominant text direction based on the first significant character
        /// </summary>
        public static FlowDirection GetTextDirection(string text)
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
        public static bool ContainsHebrew(string text)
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

        /// <summary>
        /// Detects if the text contains Arabic characters
        /// </summary>
        public static bool ContainsArabic(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;

            // Arabic Unicode range: 0x0600 to 0x06FF
            foreach (char c in text)
            {
                if (c >= 0x0600 && c <= 0x06FF)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Detects if the text contains RTL characters (Hebrew or Arabic)
        /// </summary>
        public static bool ContainsRTL(string text)
        {
            return ContainsHebrew(text) || ContainsArabic(text);
        }
    }
}
