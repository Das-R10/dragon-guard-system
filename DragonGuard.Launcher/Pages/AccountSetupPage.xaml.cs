using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using DragonGuard.Launcher.Services;

namespace DragonGuard.Launcher.Pages
{
    /// <summary>
    /// Interaction logic for AccountSetupPage.xaml
    /// </summary>
    public partial class AccountSetupPage : UserControl
    {
        private MainWindow _mainWindow;
        private BackendClient _backendClient;
        private bool _isConnected = false;

        public AccountSetupPage(MainWindow mainWindow)
        {
            InitializeComponent();
            _mainWindow = mainWindow;
            _backendClient = new BackendClient();

            // Pre-fill if already configured
            if (!string.IsNullOrEmpty(_mainWindow.Config.ApiBaseUrl))
            {
                BackendUrlTextBox.Text = _mainWindow.Config.ApiBaseUrl;
            }
        }

        private async void ConnectButton_Click(object sender, RoutedEventArgs e)
        {
            // Reset UI
            ErrorPanel.Visibility = Visibility.Collapsed;
            SuccessPanel.Visibility = Visibility.Collapsed;
            ConnectButton.Visibility = Visibility.Collapsed;
            LoadingPanel.Visibility = Visibility.Visible;

            string backendUrl = BackendUrlTextBox.Text.Trim();
            string token = TokenTextBox.Text.Trim();

            if (string.IsNullOrEmpty(backendUrl) || string.IsNullOrEmpty(token))
            {
                ShowError("Please enter both the backend URL and company token.");
                return;
            }

            try
            {
                // Validate connection by attempting to register
                var result = await _backendClient.ValidateTokenAsync(backendUrl, token);

                if (result.Success)
                {
                    // Save configuration
                    _mainWindow.Config.ApiBaseUrl = backendUrl;
                    _mainWindow.Config.CompanyToken = token;
                    _mainWindow.Config.Save();

                    // Show success
                    LoadingPanel.Visibility = Visibility.Collapsed;
                    SuccessPanel.Visibility = Visibility.Visible;
                    ConnectedCompanyText.Text = $"Connected to DragonGuard";
                    ContinueButton.Visibility = Visibility.Visible;
                    _isConnected = true;
                }
                else
                {
                    ShowError(result.ErrorMessage ?? "Invalid token or unable to connect.");
                }
            }
            catch (Exception ex)
            {
                ShowError($"Connection error: {ex.Message}");
            }
        }

        private void ShowError(string message)
        {
            LoadingPanel.Visibility = Visibility.Collapsed;
            ConnectButton.Visibility = Visibility.Visible;
            ErrorText.Text = message;
            ErrorPanel.Visibility = Visibility.Visible;
        }

        private void ContinueButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isConnected)
            {
                _mainWindow.MarkStepComplete(2);
            }
        }
    }
}
