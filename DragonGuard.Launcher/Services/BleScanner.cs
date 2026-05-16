using System;
using System.Collections.Generic;
using System.Linq;
using Windows.Devices.Bluetooth.Advertisement;

namespace DragonGuard.Launcher.Services
{
    /// <summary>
    /// BLE scanner for discovering nearby Bluetooth devices
    /// Uses WinRT BluetoothLEAdvertisementWatcher
    /// </summary>
    public class BleScanner
    {
        private BluetoothLEAdvertisementWatcher? _watcher;
        private readonly Dictionary<ulong, BleDeviceInfo> _discoveredDevices = new();
        private readonly object _lockObj = new object();

        public event Action<BleDeviceInfo>? DeviceDiscovered;

        public void StartScanning()
        {
            StopScanning();
            _discoveredDevices.Clear();

            _watcher = new BluetoothLEAdvertisementWatcher
            {
                ScanningMode = BluetoothLEScanningMode.Active
            };

            _watcher.Received += OnAdvertisementReceived;
            _watcher.Start();
        }

        public void StopScanning()
        {
            if (_watcher != null)
            {
                _watcher.Received -= OnAdvertisementReceived;
                _watcher.Stop();
                _watcher = null;
            }
        }

        private void OnAdvertisementReceived(
            BluetoothLEAdvertisementWatcher sender,
            BluetoothLEAdvertisementReceivedEventArgs args)
        {
            var mac = MacAddressFromUlong(args.BluetoothAddress);
            var name = args.Advertisement.LocalName;
            var rssi = args.RawSignalStrengthInDBm;

            lock (_lockObj)
            {
                var device = new BleDeviceInfo
                {
                    MacAddress = mac,
                    Name = name,
                    Rssi = rssi,
                    LastSeen = DateTime.UtcNow
                };

                _discoveredDevices[args.BluetoothAddress] = device;
                DeviceDiscovered?.Invoke(device);
            }
        }

        private static string MacAddressFromUlong(ulong address)
        {
            var bytes = BitConverter.GetBytes(address);
            return string.Join(":", bytes.Take(6).Reverse().Select(b => b.ToString("X2")));
        }
    }

    public class BleDeviceInfo
    {
        public string MacAddress { get; set; } = string.Empty;
        public string? Name { get; set; }
        public int Rssi { get; set; }
        public DateTime LastSeen { get; set; }

        public override string ToString()
        {
            return $"{Name ?? "Unknown"} ({MacAddress}) - {Rssi} dBm";
        }
    }
}
