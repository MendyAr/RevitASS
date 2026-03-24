using System;
using System.IO;
using Newtonsoft.Json;

namespace Structor.Core.Configuration
{
    /// <summary>
    /// Application settings for cloud API connection and Firebase authentication.
    /// </summary>
    public class AppSettings
    {
        /// <summary>
        /// Base URL of the cloud API server
        /// </summary>
        public string CloudApiUrl { get; set; } = "https://structor-server-826392128066.us-central1.run.app";
        //public string CloudApiUrl { get; set; } = "http://localhost:8000"; // Local development
        // ─────────────────────────────────────────────────────────────────
        // Firebase Configuration
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// Firebase Web API Key (from Firebase Console → Project Settings)
        /// </summary>
        public string FirebaseApiKey { get; set; } = "AIzaSyBRaHNAj4uygHYYMfW06RPuobZhJ-RqtdM";

        /// <summary>
        /// Firebase Project ID
        /// </summary>
        public string FirebaseProjectId { get; set; } = "structor-10d26";

        /// <summary>
        /// Firebase Auth Domain
        /// </summary>
        public string FirebaseAuthDomain { get; set; } = "structor-10d26.firebaseapp.com";

        /// <summary>
        /// Firebase Storage Bucket
        /// </summary>
        public string FirebaseStorageBucket { get; set; } = "structor-10d26.firebasestorage.app";

        /// <summary>
        /// Firebase Messaging Sender ID
        /// </summary>
        public string FirebaseMessagingSenderId { get; set; } = "826392128066";

        /// <summary>
        /// Firebase App ID
        /// </summary>
        public string FirebaseAppId { get; set; } = "1:826392128066:web:a249e9b24eab5cba45dbdb";

        /// <summary>
        /// Firebase Measurement ID (for Analytics)
        /// </summary>
        public string FirebaseMeasurementId { get; set; } = "G-WWXRE0LS6Z";

        // ─────────────────────────────────────────────────────────────────
        // Firebase Auth Tokens (DPAPI encrypted via TokenProtector)
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// Encrypted Firebase ID Token (used as Bearer token for API calls)
        /// </summary>
        public string FirebaseIdToken { get; set; } = "";

        /// <summary>
        /// Encrypted Firebase Refresh Token (for session renewal)
        /// </summary>
        public string FirebaseRefreshToken { get; set; } = "";

        /// <summary>
        /// Firebase User ID (UID)
        /// </summary>
        public string FirebaseUserId { get; set; } = "";

        /// <summary>
        /// User email address
        /// </summary>
        public string FirebaseEmail { get; set; } = "";

        // ─────────────────────────────────────────────────────────────────
        // Application Settings
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// Preferred language for AI responses (he/en)
        /// </summary>
        public string PreferredLanguage { get; set; } = "he";

        /// <summary>
        /// Request timeout in seconds
        /// </summary>
        public int RequestTimeoutSeconds { get; set; } = 300;

        /// <summary>
        /// Enable agentic mode (ADK Task API) instead of legacy chat API
        /// </summary>
        public bool UseAgenticMode { get; set; } = true;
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
                // Production Cloud Run URL
                CloudApiUrl = "https://structor-server-826392128066.us-central1.run.app",
                //CloudApiUrl = "http://localhost:8000", // Local development

                // Firebase Configuration
                FirebaseApiKey = "AIzaSyBRaHNAj4uygHYYMfW06RPuobZhJ-RqtdM",
                FirebaseProjectId = "structor-10d26",
                FirebaseAuthDomain = "structor-10d26.firebaseapp.com",
                FirebaseStorageBucket = "structor-10d26.firebasestorage.app",
                FirebaseMessagingSenderId = "826392128066",
                FirebaseAppId = "1:826392128066:web:a249e9b24eab5cba45dbdb",
                FirebaseMeasurementId = "G-WWXRE0LS6Z",

                // Firebase Auth (empty until user logs in)
                FirebaseIdToken = "",
                FirebaseRefreshToken = "",
                FirebaseUserId = "",
                FirebaseEmail = "",

                // Application Settings
                PreferredLanguage = "he",
                RequestTimeoutSeconds = 300,
                UseAgenticMode = true
            };
        }
    }
}
