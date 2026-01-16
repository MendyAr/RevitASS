using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Structor.Services;

namespace Structor
{
    /// <summary>
    /// Firebase authentication login dialog.
    /// Supports sign-in and sign-up with strong password validation.
    /// </summary>
    public partial class FirebaseLoginDialog : Window
    {
        private readonly FirebaseAuthService _authService;
        private readonly SolidColorBrush _successBrush = new SolidColorBrush(Color.FromRgb(34, 197, 94));
        private readonly SolidColorBrush _mutedBrush;

        public bool IsSignUp { get; private set; }
        public FirebaseAuthSession AuthSession { get; private set; }

        public FirebaseLoginDialog()
        {
            InitializeComponent();
            _mutedBrush = (SolidColorBrush)FindResource("TextMutedBrush");
            SetSignUpMode(false);
            _authService = new FirebaseAuthService(Core.Configuration.SettingsManager.Settings.FirebaseApiKey);
        }

        public string Email => EmailTextBox.Text?.Trim();
        public string Password => PasswordBox.Password;
        public string ConfirmPassword => ConfirmPasswordBox.Password;

        #region Event Handlers

        private void OnWindowDrag(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
                DragMove();
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private async void OnForgotPasswordClick(object sender, RoutedEventArgs e)
        {
            var email = Email;
            if (string.IsNullOrWhiteSpace(email))
            {
                SetError("Please enter your email address first.");
                return;
            }

            SetLoading(true);
            SetError(null);

            try
            {
                await _authService.SendPasswordResetEmailAsync(email);
                MessageBox.Show(
                    $"Password reset email sent to {email}.\nPlease check your inbox.",
                    "Password Reset",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                SetError(ex.Message);
            }
            finally
            {
                SetLoading(false);
            }
        }

        private async void OnPrimaryActionClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(Email))
            {
                SetError("Email is required.");
                return;
            }

            if (string.IsNullOrWhiteSpace(Password))
            {
                SetError("Password is required.");
                return;
            }

            if (IsSignUp)
            {
                var validation = ValidatePassword(Password);
                if (!validation.IsValid)
                {
                    SetError(validation.Message);
                    return;
                }

                if (Password != ConfirmPassword)
                {
                    SetError("Passwords do not match.");
                    return;
                }
            }

            await SignInAsync();
        }

        private void OnSignInTabClick(object sender, RoutedEventArgs e) => SetSignUpMode(false);
        private void OnSignUpTabClick(object sender, RoutedEventArgs e) => SetSignUpMode(true);

        #endregion

        #region Password Validation

        private (bool IsValid, string Message) ValidatePassword(string password)
        {
            if (password.Length < 8)
                return (false, "Password must be at least 8 characters.");

            if (!password.Any(char.IsUpper))
                return (false, "Password must contain at least one uppercase letter.");

            if (!password.Any(char.IsLower))
                return (false, "Password must contain at least one lowercase letter.");

            if (!password.Any(char.IsDigit))
                return (false, "Password must contain at least one number.");

            if (!Regex.IsMatch(password, @"[!@#$%^&*(),.?""':{}|<>]"))
                return (false, "Password must contain at least one special character.");

            return (true, null);
        }

        private void UpdatePasswordRequirements(string password)
        {
            ReqLength.Foreground = password.Length >= 8 ? _successBrush : _mutedBrush;
            ReqUpper.Foreground = password.Any(char.IsUpper) ? _successBrush : _mutedBrush;
            ReqLower.Foreground = password.Any(char.IsLower) ? _successBrush : _mutedBrush;
            ReqNumber.Foreground = password.Any(char.IsDigit) ? _successBrush : _mutedBrush;
            ReqSpecial.Foreground = Regex.IsMatch(password, @"[!@#$%^&*(),.?""':{}|<>]") ? _successBrush : _mutedBrush;
        }

        #endregion

        #region Auth

        private async Task SignInAsync()
        {
            SetLoading(true);
            SetError(null);

            try
            {
                AuthSession = IsSignUp
                    ? await _authService.SignUpAsync(Email, Password)
                    : await _authService.SignInWithEmailPasswordAsync(Email, Password);

                DialogResult = true;
            }
            catch (Exception ex)
            {
                // Show full error for debugging
                var errorMsg = ex.Message;
                if (ex.InnerException != null)
                    errorMsg += $"\n\nInner: {ex.InnerException.Message}";

                System.Diagnostics.Debug.WriteLine($"Auth error: {ex}");
                SetError(errorMsg);
            }
            finally
            {
                SetLoading(false);
            }
        }

        #endregion

        #region UI State

        public void SetError(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                ErrorText.Text = "";
                ErrorBorder.Visibility = Visibility.Collapsed;
                return;
            }

            ErrorText.Text = message;
            ErrorBorder.Visibility = Visibility.Visible;
        }

        private void SetLoading(bool isLoading)
        {
            LoadingPanel.Visibility = isLoading ? Visibility.Visible : Visibility.Collapsed;
            PrimaryActionButton.IsEnabled = !isLoading;
            SignInTabButton.IsEnabled = !isLoading;
            SignUpTabButton.IsEnabled = !isLoading;

            if (isLoading)
            {
                ((System.Windows.Controls.TextBlock)LoadingPanel.Children[0]).Text =
                    IsSignUp ? "Creating account..." : "Signing in...";
            }
        }

        private void SetSignUpMode(bool isSignUp)
        {
            IsSignUp = isSignUp;
            TitleText.Text = isSignUp ? "Create account" : "Welcome back";
            SubtitleText.Text = isSignUp ? "Start your Structor journey" : "Sign in to continue to Structor";
            PrimaryActionButton.Content = isSignUp ? "Create account" : "Sign in";
            ConfirmPasswordRow.Visibility = isSignUp ? Visibility.Visible : Visibility.Collapsed;
            PasswordRequirementsPanel.Visibility = isSignUp ? Visibility.Visible : Visibility.Collapsed;
            ForgotPasswordButton.Visibility = isSignUp ? Visibility.Collapsed : Visibility.Visible;

            var accent = (Brush)FindResource("AccentBrush");
            var muted = (Brush)FindResource("TextMutedBrush");

            SignInTabButton.Background = isSignUp ? Brushes.Transparent : accent;
            SignInTabButton.Foreground = isSignUp ? muted : Brushes.White;
            SignUpTabButton.Background = isSignUp ? accent : Brushes.Transparent;
            SignUpTabButton.Foreground = isSignUp ? Brushes.White : muted;

            SetError(null);
        }

        #endregion

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            _authService?.Dispose();
        }
    }
}
