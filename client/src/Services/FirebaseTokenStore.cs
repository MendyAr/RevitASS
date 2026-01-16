using Structor.Core.Configuration;
using Structor.Core.Security;

namespace Structor.Services
{
    /// <summary>
    /// Secure storage for Firebase authentication tokens.
    /// Uses DPAPI encryption via TokenProtector.
    /// </summary>
    public class FirebaseTokenStore
    {
        private readonly AppSettings _settings;

        public FirebaseTokenStore(AppSettings settings)
        {
            _settings = settings;
        }

        /// <summary>
        /// Get decrypted Firebase ID token.
        /// </summary>
        public string GetIdToken()
        {
            return TokenProtector.Unprotect(_settings.FirebaseIdToken);
        }

        /// <summary>
        /// Get decrypted Firebase refresh token.
        /// </summary>
        public string GetRefreshToken()
        {
            return TokenProtector.Unprotect(_settings.FirebaseRefreshToken);
        }

        /// <summary>
        /// Get stored Firebase user ID.
        /// </summary>
        public string GetUserId()
        {
            return _settings.FirebaseUserId;
        }

        /// <summary>
        /// Get stored user email.
        /// </summary>
        public string GetEmail()
        {
            return _settings.FirebaseEmail;
        }

        /// <summary>
        /// Check if user is authenticated (has tokens).
        /// </summary>
        public bool HasTokens()
        {
            return !string.IsNullOrEmpty(_settings.FirebaseIdToken) &&
                   !string.IsNullOrEmpty(_settings.FirebaseRefreshToken);
        }

        /// <summary>
        /// Save authentication session securely.
        /// </summary>
        public void Save(FirebaseAuthSession session)
        {
            _settings.FirebaseIdToken = TokenProtector.Protect(session.IdToken);
            _settings.FirebaseRefreshToken = TokenProtector.Protect(session.RefreshToken);
            _settings.FirebaseUserId = session.LocalId ?? "";
            _settings.FirebaseEmail = session.Email ?? "";
            SettingsManager.Save();
        }

        /// <summary>
        /// Clear all stored tokens (logout).
        /// </summary>
        public void Clear()
        {
            _settings.FirebaseIdToken = "";
            _settings.FirebaseRefreshToken = "";
            _settings.FirebaseUserId = "";
            _settings.FirebaseEmail = "";
            SettingsManager.Save();
        }
    }
}
