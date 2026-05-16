using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DragonGuard.Launcher.Services;

namespace DragonGuard.Launcher.Pages
{
    /// <summary>
    /// Interaction logic for StatusPage.xaml
    /// </summary>
    public partial class StatusPage : UserControl
    {
        private MainWindow _mainWindow;
        private BackendClient _backendClient;
        private AgentService _agentService;
        private BleScanner _bleScanner;
        private DispatcherTimer _statusTimer;

        public StatusPage(MainWindow mainWindow)
        {
            InitializeComponent();
            _mainWindow = mainWindow;
            _backendClient = new BackendClient();
            _agentService = new AgentService();
            _bleScanner = new BleScanner();

            InitializeTimer();
            CheckSetupComplete();
            RefreshStatus();

            this.Loaded += StatusPage_Loaded;
            this.Unloaded += StatusPage_Unloaded;
        }

        private void StatusPage_Loaded(object sender, RoutedEventArgs e)
        {
            _statusTimer?.Start();
            StartBleMonitoring();
        }

        private void StatusPage_Unloaded(object sender, RoutedEventArgs e)
        {
            _statusTimer?.Stop();
            _bleScanner?.StopScanning();
        }

        private void InitializeTimer()
        {
            _statusTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(5)
            };
            _statusTimer.Tick += async (s, e) => await RefreshStatusAsync();
        }

        private void CheckSetupComplete()
        {
            // Show setup complete banner if we just finished setup
            if (!string.IsNullOrEmpty(_mainWindow.Config.CompanyToken) &&
                !string.IsNullOrEmpty(_mainWindow.Config.OwnerBleMacAddress))
            {
                SetupCompleteBanner.Visibility = Visibility.Visible;
                MinimizeButton.Visibility = Visibility.Visible;
            }
        }

        private void RefreshStatus()
        {
            _ = RefreshStatusAsync();
        }

        private async Task RefreshStatusAsync()
        {
            await Task.WhenAll(
                CheckBackendStatus(),
                CheckAgentStatus(),
                UpdateDeviceInfo()
            );
        }

        private async Task CheckBackendStatus()
        {
            bool isRunning = await _backendClient.HealthCheckAsync();

            Dispatcher.Invoke(() =>
            {
                if (isRunning)
                {
                    BackendStatusDot.Fill = (SolidColorBrush)FindResource("AccentGreenBrush");
                    BackendStatusText.Text = "Backend running";
                    StartBackendButton.Visibility = Visibility.Collapsed;
                }
                else
                {
                    BackendStatusDot.Fill = (SolidColorBrush)FindResource("AccentRedBrush");
                    BackendStatusText.Text = "Backend offline";
                    StartBackendButton.Visibility = Visibility.Visible;
                }
            });
        }

        private async Task CheckAgentStatus()
        {
            bool isRunning = await _agentService.IsRunningAsync();

            Dispatcher.Invoke(() =>
            {
                if (isRunning)
                {
                    AgentStatusDot.Fill = (SolidColorBrush)FindResource("AccentGreenBrush");
                    AgentStatusText.Text = "Agent active";
                    StartAgentButton.Visibility = Visibility.Collapsed;
                }
                else
                {
                    AgentStatusDot.Fill = (SolidColorBrush)FindResource("AccentRedBrush");
                    AgentStatusText.Text = "Agent stopped";
                    StartAgentButton.Visibility = Visibility.Visible;
                }
            });
        }

        private Task UpdateDeviceInfo()
        {
            string mac = _mainWindow.Config.OwnerBleMacAddress ?? "Not paired";

            Dispatcher.Invoke(() =>
            {
                DeviceMacText.Text = mac;

                // Check if device is in range
                if (!string.IsNullOrEmpty(_mainWindow.Config.OwnerBleMacAddress))
                {
                    DeviceRssiText.Text = "Scanning for device...";
                }
            });

            return Task.CompletedTask;
        }

        private void StartBleMonitoring()
        {
            if (string.IsNullOrEmpty(_mainWindow.Config.OwnerBleMacAddress))
                return;

            _bleScanner.DeviceDiscovered += (device) =>
            {
                if (device.MacAddress.Equals(_mainWindow.Config.OwnerBleMacAddress, StringComparison.OrdinalIgnoreCase))
                {
                    Dispatcher.Invoke(() =>
                    {
                        UpdateDeviceSignalUI(device.Rssi);
                    });
                }
            };

            _bleScanner.StartScanning();
        }

        private void UpdateDeviceSignalUI(int rssi)
        {
            DeviceRssiText.Text = $"Signal: {rssi} dBm";

            if (rssi > -60)
            {
                DeviceSignalDot.Fill = (SolidColorBrush)FindResource("AccentGreenBrush");
            }
            else if (rssi > -75)
            {
                DeviceSignalDot.Fill = (SolidColorBrush)FindResource("AccentAmberBrush");
            }
            else
            {
                DeviceSignalDot.Fill = (SolidColorBrush)FindResource("AccentRedBrush");
            }
        }

        private void StartBackendButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string installDir = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule?.FileName)
                    ?? AppContext.BaseDirectory;
                string backendPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "DragonGuard",
                    "DragonGuardBackend.exe");

                if (!File.Exists(backendPath))
                {
                    // Try alternative path
                    backendPath = Path.Combine(installDir, "DragonGuardBackend.exe");
                }

                if (File.Exists(backendPath))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = backendPath,
                        WorkingDirectory = Path.GetDirectoryName(backendPath),
                        UseShellExecute = false,
                        CreateNoWindow = true
                    });
                }
                else
                {
                    MessageBox.Show(
                        "Backend executable not found. Please ensure DragonGuard is properly installed.",
                        "Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to start backend: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }

            // Refresh status after a delay
            Task.Delay(2000).ContinueWith(_ => Dispatcher.Invoke(RefreshStatus));
        }

        private void StartAgentButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                _agentService.StartService();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Failed to start agent service: {ex.Message}\n\nYou may need to run as administrator.",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }

            // Refresh status after a delay
            Task.Delay(2000).ContinueWith(_ => Dispatcher.Invoke(RefreshStatus));
        }

        private void FreezeButton_Click(object sender, RoutedEventArgs e)
        {
            // TODO: Show TOTP dialog and call freeze endpoint
            MessageBox.Show(
                "To freeze this device, use the web dashboard and provide your authenticator code.",
                "Freeze Device",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private void UnfreezeButton_Click(object sender, RoutedEventArgs e)
        {
            // TODO: Call unfreeze endpoint
            MessageBox.Show(
                "Unfreeze functionality coming soon.",
                "Unfreeze Device",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private void MinimizeButton_Click(object sender, RoutedEventArgs e)
        {
            _mainWindow.MinimizeToTray();
        }
    }
}
