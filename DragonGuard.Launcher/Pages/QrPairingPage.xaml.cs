using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using QRCoder;
using DragonGuard.Launcher.Services;
using Newtonsoft.Json;

namespace DragonGuard.Launcher.Pages
{
    /// <summary>
    /// Interaction logic for QrPairingPage.xaml
    /// </summary>
    public partial class QrPairingPage : UserControl
    {
        private MainWindow _mainWindow;
        private BackendClient _backendClient;
        private string? _pairingToken;
        private CancellationTokenSource? _pollingCts;
        private DispatcherTimer? _expiryTimer;
        private DateTime _expiresAt;

        public QrPairingPage(MainWindow mainWindow)
        {
            InitializeComponent();
            _mainWindow = mainWindow;
            _backendClient = new BackendClient();
            _backendClient.SetCredentials(_mainWindow.Config.ApiBaseUrl, _mainWindow.Config.CompanyToken);

            Loaded += QrPairingPage_Loaded;
            Unloaded += QrPairingPage_Unloaded;
        }

        private void QrPairingPage_Loaded(object sender, RoutedEventArgs e)
        {
            GenerateQrCodeAsync();
        }

        private void QrPairingPage_Unloaded(object sender, RoutedEventArgs e)
        {
            _pollingCts?.Cancel();
            _expiryTimer?.Stop();
        }

        private async void GenerateQrCodeAsync()
        {
            try
            {
                // FIX: start with QR border hidden until image is ready; show loading spinner
                QrCodeBorder.Visibility = Visibility.Collapsed;
                LoadingPanel.Visibility = Visibility.Visible;
                ErrorPanel.Visibility = Visibility.Collapsed;
                SuccessPanel.Visibility = Visibility.Collapsed;
                TimerPanel.Visibility = Visibility.Collapsed;

                // First, check if backend is reachable
                var healthOk = await _backendClient.HealthCheckAsync();
                if (!healthOk)
                {
                    throw new Exception($"Cannot connect to backend at {_mainWindow.Config.ApiBaseUrl}. Please ensure the backend is running.");
                }

                // Request pairing token using BackendClient
                var (success, token, qrUrl, error) = await _backendClient.RequestPairingTokenAsync(_mainWindow.Config.DeviceId);

                if (!success)
                {
                    throw new Exception(error ?? "Unknown error occurred");
                }

                _pairingToken = token;
                _expiresAt = DateTime.UtcNow.AddSeconds(300); // 5 minutes

                // Generate QR code image
                string fullQrUrl = $"{_mainWindow.Config.ApiBaseUrl}{qrUrl}";
                GenerateAndDisplayQrCode(fullQrUrl);

                // FIX: only show the QR border once the image is successfully rendered
                LoadingPanel.Visibility = Visibility.Collapsed;
                QrCodeBorder.Visibility = Visibility.Visible;
                QrStatusText.Text = "Scan with your phone";
                TimerPanel.Visibility = Visibility.Visible;

                // Start expiry timer
                _expiryTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromSeconds(1)
                };
                _expiryTimer.Tick += ExpiryTimer_Tick;
                _expiryTimer.Start();

                // Start polling for pairing status
                StartPollingStatus();
            }
            catch (Exception ex)
            {
                // FIX: always hide the QR border on failure so blank card doesn't linger
                LoadingPanel.Visibility = Visibility.Collapsed;
                QrCodeBorder.Visibility = Visibility.Collapsed;
                ErrorText.Text = $"Failed to generate QR code: {ex.Message}";
                ErrorPanel.Visibility = Visibility.Visible;
            }
        }

        private void GenerateAndDisplayQrCode(string url)
        {
            try
            {
                using var qrGenerator = new QRCodeGenerator();
                var qrCodeData = qrGenerator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
                using var qrCode = new PngByteQRCode(qrCodeData);
                byte[] pngBytes = qrCode.GetGraphic(20);

                var bitmap = new BitmapImage();
                using (var stream = new MemoryStream(pngBytes))
                {
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = stream;
                    bitmap.DecodePixelWidth = 256;
                    bitmap.EndInit();
                }
                bitmap.Freeze();

                QrCodeImage.Source = bitmap;
            }
            catch (Exception ex)
            {
                throw new Exception($"QR generation failed: {ex.Message}");
            }
        }

        private void ExpiryTimer_Tick(object? sender, EventArgs e)
        {
            var remaining = _expiresAt - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                _expiryTimer?.Stop();
                TimerText.Text = "Expired";
                QrStatusText.Text = "QR code has expired";
                _pollingCts?.Cancel();
                ErrorText.Text = "QR code expired. Please try again.";
                ErrorPanel.Visibility = Visibility.Visible;
                QrCodeBorder.Visibility = Visibility.Collapsed;
                TimerPanel.Visibility = Visibility.Collapsed;
            }
            else
            {
                TimerText.Text = $"{(int)remaining.TotalMinutes}:{remaining.Seconds:D2}";
            }
        }

        private async void StartPollingStatus()
        {
            _pollingCts = new CancellationTokenSource();
            await PollStatusAsync(_pollingCts.Token);
        }

        private async Task PollStatusAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var (success, status, macAddress, error) = await _backendClient.GetPairingStatusAsync(_pairingToken);

                    if (success)
                    {
                        if (status == "confirmed")
                        {
                            // Pairing successful!
                            _pollingCts?.Cancel();
                            _expiryTimer?.Stop();

                            // Save the paired MAC address
                            _mainWindow.Config.OwnerBleMacAddress = macAddress;
                            _mainWindow.Config.Save();

                            // Show success UI
                            Dispatcher.Invoke(() =>
                            {
                                QrCodeBorder.Visibility = Visibility.Collapsed;
                                LoadingPanel.Visibility = Visibility.Collapsed;
                                TimerPanel.Visibility = Visibility.Collapsed;
                                SuccessPanel.Visibility = Visibility.Visible;
                                PairedMacText.Text = $"Phone MAC: {macAddress}";
                            });

                            return;
                        }
                        else if (status == "expired")
                        {
                            _pollingCts?.Cancel();
                            Dispatcher.Invoke(() =>
                            {
                                ErrorText.Text = "QR code expired. Please try again.";
                                ErrorPanel.Visibility = Visibility.Visible;
                                QrCodeBorder.Visibility = Visibility.Collapsed;
                                TimerPanel.Visibility = Visibility.Collapsed;
                            });
                            return;
                        }
                    }
                }
                catch
                {
                    // Ignore polling errors, continue polling
                }

                // Poll every 2 seconds
                await Task.Delay(2000, ct);
            }
        }

        private void ContinueButton_Click(object sender, RoutedEventArgs e)
        {
            _mainWindow.MarkStepComplete(3);
        }

        private void RetryButton_Click(object sender, RoutedEventArgs e)
        {
            GenerateQrCodeAsync();
        }

        private void ManualPairButton_Click(object sender, RoutedEventArgs e)
        {
            // Navigate to the regular pairing page for manual MAC entry
            _mainWindow.NavigateToStep(3);
        }
    }
}