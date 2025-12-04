using System;
using System.IO;
using Newtonsoft.Json;

namespace Structor.Core.Configuration
{
    /// <summary>
    /// Application settings for cloud API connection
    /// </summary>
    public class AppSettings
    {
        /// <summary>
        /// Base URL of the cloud API server
        /// </summary>
        public string CloudApiUrl { get; set; } = "http://localhost:8000";

        /// <summary>
        /// API key for authentication with the cloud server
        /// </summary>
        public string ApiKey { get; set; } = "";

        /// <summary>
        /// Preferred language for AI responses (he/en)
        /// </summary>
        public string PreferredLanguage { get; set; } = "he";

        /// <summary>
        /// Request timeout in seconds
        /// </summary>
        public int RequestTimeoutSeconds { get; set; } = 300;
    }

    /// <summary>
    /// Manages loading and saving of application settings
    /// </summary>
    public static class SettingsManager
    {
        private static readonly string SettingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Structor",
            "settings.json"
        );

        private static AppSettings _settings;

        /// <summary>
        /// Gets the current settings instance
        /// </summary>
        public static AppSettings Settings
        {
            get
            {
                if (_settings == null)
                    _settings = Load();
                return _settings;
            }
        }

        /// <summary>
        /// Load settings from file or return defaults
        /// </summary>
        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    var json = File.ReadAllText(SettingsPath);
                    var settings = JsonConvert.DeserializeObject<AppSettings>(json);
                    return settings ?? GetDefaultSettings();
                }
            }
            catch
            {
                // Return defaults on error
            }
            return GetDefaultSettings();
        }

        /// <summary>
        /// Save current settings to file
        /// </summary>
        public static void Save()
        {
            try
            {
                var dir = Path.GetDirectoryName(SettingsPath);
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                var json = JsonConvert.SerializeObject(_settings, Formatting.Indented);
                File.WriteAllText(SettingsPath, json);
            }
            catch
            {
                // Ignore save errors
            }
        }

        /// <summary>
        /// Reset settings to defaults
        /// </summary>
        public static void Reset()
        {
            _settings = GetDefaultSettings();
            Save();
        }

        /// <summary>
        /// Get default settings
        /// </summary>
        private static AppSettings GetDefaultSettings()
        {
            return new AppSettings
            {
                // Default to localhost for development
                CloudApiUrl = "http://localhost:8000",
                ApiKey = "sk_structor_b1234af885878900dff28e63073286f8f07bc111f172e411e189f6ae7532f389",
                PreferredLanguage = "he",
                RequestTimeoutSeconds = 300
            };
        }
    }
}
