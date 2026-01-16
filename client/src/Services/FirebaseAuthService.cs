using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Structor.Services
{
    /// <summary>
    /// Firebase Authentication session data
    /// </summary>
    public sealed class FirebaseAuthSession
    {
        public string IdToken { get; set; }
        public string RefreshToken { get; set; }
        public int ExpiresInSeconds { get; set; }
        public string LocalId { get; set; }
        public string Email { get; set; }
    }

    /// <summary>
    /// Firebase Authentication service using REST API.
    /// Handles email/password sign-in, sign-up, token refresh, and password reset.
    /// </summary>
    public class FirebaseAuthService : IDisposable
    {
        private readonly HttpClient _httpClient;
        private readonly string _apiKey;
        private bool _isDisposed;

        private const string AuthBaseUrl = "https://identitytoolkit.googleapis.com/v1";
        private const string TokenRefreshUrl = "https://securetoken.googleapis.com/v1";

        public FirebaseAuthService(string apiKey)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new ArgumentException("Firebase API key is required.", nameof(apiKey));

            _apiKey = apiKey;
            _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        public async Task<FirebaseAuthSession> SignInWithEmailPasswordAsync(string email, string password)
        {
            var payload = new { email, password, returnSecureToken = true };
            var url = $"{AuthBaseUrl}/accounts:signInWithPassword?key={_apiKey}";
            var result = await PostJsonAsync(url, payload);
            return ParseSession(result);
        }

        public async Task<FirebaseAuthSession> SignUpAsync(string email, string password)
        {
            var payload = new { email, password, returnSecureToken = true };
            var url = $"{AuthBaseUrl}/accounts:signUp?key={_apiKey}";
            var result = await PostJsonAsync(url, payload);
            return ParseSession(result);
        }

        public async Task<FirebaseAuthSession> RefreshTokenAsync(string refreshToken)
        {
            var payload = new { grant_type = "refresh_token", refresh_token = refreshToken };
            var url = $"{TokenRefreshUrl}/token?key={_apiKey}";
            var result = await PostJsonAsync(url, payload);

            return new FirebaseAuthSession
            {
                IdToken = result["id_token"]?.ToString(),
                RefreshToken = result["refresh_token"]?.ToString(),
                ExpiresInSeconds = int.TryParse(result["expires_in"]?.ToString(), out var exp) ? exp : 3600,
                LocalId = result["user_id"]?.ToString(),
            };
        }

        public async Task SendPasswordResetEmailAsync(string email)
        {
            var payload = new { requestType = "PASSWORD_RESET", email };
            var url = $"{AuthBaseUrl}/accounts:sendOobCode?key={_apiKey}";
            await PostJsonAsync(url, payload);
        }

        public static bool IsTokenExpiring(string idToken, TimeSpan skew)
        {
            var expiresAt = GetTokenExpiry(idToken);
            return !expiresAt.HasValue || expiresAt.Value <= DateTimeOffset.UtcNow.Add(skew);
        }

        public static DateTimeOffset? GetTokenExpiry(string idToken)
        {
            if (string.IsNullOrWhiteSpace(idToken)) return null;
            var parts = idToken.Split('.');
            if (parts.Length < 2) return null;

            try
            {
                var payloadJson = Encoding.UTF8.GetString(Base64UrlDecode(parts[1]));
                var payload = JObject.Parse(payloadJson);
                var exp = payload["exp"]?.Value<long?>();
                return exp.HasValue ? DateTimeOffset.FromUnixTimeSeconds(exp.Value) : null;
            }
            catch { return null; }
        }

        public static string GetUserIdFromToken(string idToken)
        {
            if (string.IsNullOrWhiteSpace(idToken)) return null;
            var parts = idToken.Split('.');
            if (parts.Length < 2) return null;

            try
            {
                var payloadJson = Encoding.UTF8.GetString(Base64UrlDecode(parts[1]));
                var payload = JObject.Parse(payloadJson);
                return payload["user_id"]?.ToString() ?? payload["sub"]?.ToString();
            }
            catch { return null; }
        }

        private async Task<JObject> PostJsonAsync(string url, object payload)
        {
            var json = JsonConvert.SerializeObject(payload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            HttpResponseMessage response;
            try
            {
                response = await _httpClient.PostAsync(url, content);
            }
            catch (HttpRequestException ex)
            {
                throw new InvalidOperationException($"Network error: {ex.Message}");
            }
            catch (TaskCanceledException)
            {
                throw new InvalidOperationException("Request timed out. Please check your internet connection.");
            }

            var responseJson = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(ExtractErrorMessage(responseJson));

            return JObject.Parse(responseJson);
        }

        private static FirebaseAuthSession ParseSession(JObject json) => new FirebaseAuthSession
        {
            IdToken = json["idToken"]?.ToString(),
            RefreshToken = json["refreshToken"]?.ToString(),
            ExpiresInSeconds = json["expiresIn"]?.Value<int>() ?? 3600,
            LocalId = json["localId"]?.ToString(),
            Email = json["email"]?.ToString(),
        };

        private static string ExtractErrorMessage(string responseJson)
        {
            try
            {
                var obj = JObject.Parse(responseJson);
                var message = (obj["error"] as JObject)?["message"]?.ToString();
                return message switch
                {
                    "EMAIL_NOT_FOUND" => "No account found with this email address.",
                    "INVALID_PASSWORD" => "Invalid password.",
                    "INVALID_LOGIN_CREDENTIALS" => "Invalid email or password.",
                    "USER_DISABLED" => "This account has been disabled.",
                    "EMAIL_EXISTS" => "An account with this email already exists.",
                    "WEAK_PASSWORD" => "Password should be at least 6 characters.",
                    "INVALID_EMAIL" => "Invalid email address format.",
                    "TOO_MANY_ATTEMPTS_TRY_LATER" => "Too many failed attempts. Please try again later.",
                    _ => message ?? "Authentication failed"
                };
            }
            catch { return "Authentication failed"; }
        }

        private static byte[] Base64UrlDecode(string input)
        {
            var padded = input.Replace('-', '+').Replace('_', '/');
            switch (padded.Length % 4)
            {
                case 2: padded += "=="; break;
                case 3: padded += "="; break;
            }
            return Convert.FromBase64String(padded);
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            _httpClient?.Dispose();
        }
    }
}
