using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DragonGuard.Launcher.Services;

namespace DragonGuard.Launcher.Pages
{
    /// <summary>
    /// Interaction logic for PairingPage.xaml
    /// </summary>
    public partial class PairingPage : UserControl
    {
        private MainWindow _mainWindow;
        private BleScanner _bleScanner;
        private Dictionary<string, BleDeviceInfo> _discoveredDevices = new();

        public PairingPage(MainWindow mainWindow)
        {
            InitializeComponent();
            _mainWindow = mainWindow;
            _bleScanner = new BleScanner();
            _bleScanner.DeviceDiscovered += OnDeviceDiscovered;

            // Check if already paired
            if (!string.IsNullOrEmpty(_mainWindow.Config.OwnerBleMacAddress))
            {
                ShowPairedState(_mainWindow.Config.OwnerBleMacAddress);
            }
        }

        private void QrOptionBorder_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            e.Handled = true; // FIX: stop event bubbling up the visual tree
            var qrPage = new QrPairingPage(_mainWindow);
            _mainWindow.ContentArea.Content = qrPage;
        }

        private void ManualOptionBorder_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            e.Handled = true; // FIX: stop event bubbling up the visual tree
            QrInstructions.Visibility = Visibility.Collapsed;
            StartScan();
        }

        private void ScanAgainButton_Click(object sender, RoutedEventArgs e)
        {
            PairedPanel.Visibility = Visibility.Collapsed;
            StartScan();
        }

        private async void StartScan()
        {
            _discoveredDevices.Clear();
            DevicesListPanel.Children.Clear();

            ErrorPanel.Visibility = Visibility.Collapsed;
            DevicesPanel.Visibility = Visibility.Collapsed;
            ScanningPanel.Visibility = Visibility.Visible;

            try
            {
                _bleScanner.StartScanning();

                // Stop scanning after 15 seconds
                await Task.Delay(15000);
                _bleScanner.StopScanning();

                ScanningPanel.Visibility = Visibility.Collapsed;

                if (_discoveredDevices.Count > 0)
                {
                    DevicesPanel.Visibility = Visibility.Visible;
                }
                else
                {
                    ErrorText.Text = "No Bluetooth devices found. Make sure your phone's Bluetooth is on.";
                    ErrorPanel.Visibility = Visibility.Visible;
                }
            }
            catch (Exception ex)
            {
                ScanningPanel.Visibility = Visibility.Collapsed;
                ErrorText.Text = $"Scan error: {ex.Message}";
                ErrorPanel.Visibility = Visibility.Visible;
            }
        }

        private void OnDeviceDiscovered(BleDeviceInfo device)
        {
            if (_discoveredDevices.ContainsKey(device.MacAddress))
            {
                // Update existing device RSSI
                _discoveredDevices[device.MacAddress].Rssi = device.Rssi;
                UpdateDeviceDisplay(device.MacAddress);
                return;
            }

            _discoveredDevices[device.MacAddress] = device;

            Dispatcher.Invoke(() =>
            {
                var devicePanel = CreateDevicePanel(device);
                DevicesListPanel.Children.Add(devicePanel);
            });
        }

        private Border CreateDevicePanel(BleDeviceInfo device)
        {
            var border = new Border
            {
                Background = Brushes.Transparent,
                BorderBrush = (SolidColorBrush)FindResource("BorderBrush"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(16, 12, 16, 12),
                Cursor = Cursors.Hand,
                Tag = device.MacAddress
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Device icon
            var iconBorder = new Border
            {
                Width = 40,
                Height = 40,
                Background = (SolidColorBrush)FindResource("BackgroundHoverBrush"),
                CornerRadius = new CornerRadius(20),
                Margin = new Thickness(0, 0, 12, 0)
            };
            iconBorder.Child = new TextBlock
            {
                Text = "📱",
                FontSize = 20,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(iconBorder, 0);
            grid.Children.Add(iconBorder);

            // Device info
            var infoStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var nameText = new TextBlock
            {
                Text = string.IsNullOrEmpty(device.Name) ? "Unknown Device" : device.Name,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = (SolidColorBrush)FindResource("TextPrimaryBrush")
            };
            var macText = new TextBlock
            {
                Text = device.MacAddress,
                FontSize = 11,
                Foreground = (SolidColorBrush)FindResource("TextSecondaryBrush"),
                FontFamily = new FontFamily("Consolas"),
                Margin = new Thickness(0, 2, 0, 0)
            };
            infoStack.Children.Add(nameText);
            infoStack.Children.Add(macText);
            Grid.SetColumn(infoStack, 1);
            grid.Children.Add(infoStack);

            // Signal strength
            var signalStack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Tag = "signal"
            };
            var rssiText = new TextBlock
            {
                Text = $"{device.Rssi} dBm",
                FontSize = 12,
                Foreground = (SolidColorBrush)FindResource("TextSecondaryBrush"),
                Margin = new Thickness(0, 0, 8, 0)
            };
            var barsPanel = CreateSignalBars(device.Rssi);
            signalStack.Children.Add(rssiText);
            signalStack.Children.Add(barsPanel);
            Grid.SetColumn(signalStack, 2);
            grid.Children.Add(signalStack);

            border.Child = grid;

            border.MouseLeftButtonDown += (s, e) => DevicePanel_Click(device);

            return border;
        }

        private StackPanel CreateSignalBars(int rssi)
        {
            var stack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Bottom,
                Height = 16,
                Tag = "bars"
            };

            int bars = GetSignalBars(rssi);
            var barColor = (Color)FindResource("AccentGreen");
            if (bars <= 2) barColor = (Color)FindResource("AccentAmber");
            if (bars == 1) barColor = (Color)FindResource("AccentRed");

            for (int i = 0; i < 4; i++)
            {
                var bar = new Border
                {
                    Width = 4,
                    Height = 4 + (i * 3),
                    Background = new SolidColorBrush(i < bars ? barColor : (Color)FindResource("BorderColor")),
                    Margin = new Thickness(1, 0, 1, 0),
                    VerticalAlignment = VerticalAlignment.Bottom
                };
                stack.Children.Add(bar);
            }

            return stack;
        }

        private int GetSignalBars(int rssi)
        {
            if (rssi > -60) return 4;
            if (rssi > -70) return 3;
            if (rssi > -80) return 2;
            return 1;
        }

        private void UpdateDeviceDisplay(string macAddress)
        {
            Dispatcher.Invoke(() =>
            {
                foreach (Border child in DevicesListPanel.Children)
                {
                    if (child.Tag?.ToString() == macAddress)
                    {
                        // Update signal strength
                        var grid = child.Child as Grid;
                        if (grid != null)
                        {
                            var signalPanel = grid.Children.OfType<StackPanel>().FirstOrDefault(p => p.Tag?.ToString() == "signal");
                            if (signalPanel != null)
                            {
                                var rssiText = signalPanel.Children.OfType<TextBlock>().FirstOrDefault();
                                if (rssiText != null)
                                {
                                    rssiText.Text = $"{_discoveredDevices[macAddress].Rssi} dBm";
                                }
                                var barsPanel = signalPanel.Children.OfType<StackPanel>().FirstOrDefault(p => p.Tag?.ToString() == "bars");
                                if (barsPanel != null)
                                {
                                    signalPanel.Children.Remove(barsPanel);
                                    signalPanel.Children.Add(CreateSignalBars(_discoveredDevices[macAddress].Rssi));
                                }
                            }
                        }
                        break;
                    }
                }
            });
        }

        private void DevicePanel_Click(BleDeviceInfo device)
        {
            var result = MessageBox.Show(
                $"Is this your phone?\n\n{device.Name ?? "Unknown Device"}\n{device.MacAddress}",
                "Confirm Device",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                // Save MAC address
                _mainWindow.Config.OwnerBleMacAddress = device.MacAddress;
                _mainWindow.Config.Save();

                // Stop scanning
                _bleScanner.StopScanning();

                ShowPairedState(device.MacAddress);
            }
        }

        private void ShowPairedState(string macAddress)
        {
            DevicesPanel.Visibility = Visibility.Collapsed;
            ScanningPanel.Visibility = Visibility.Collapsed;
            ErrorPanel.Visibility = Visibility.Collapsed;

            PairedDeviceText.Text = $"Device: {macAddress}\n\nYour laptop will lock when this device is out of range.";
            PairedPanel.Visibility = Visibility.Visible;
            ContinuePanel.Visibility = Visibility.Visible;
        }

        private void ContinueButton_Click(object sender, RoutedEventArgs e)
        {
            _mainWindow.MarkStepComplete(3);
        }

        private void UserControl_Unloaded(object sender, RoutedEventArgs e)
        {
            _bleScanner?.StopScanning();
        }
    }
}