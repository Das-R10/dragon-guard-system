using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth.Advertisement;
using DragonGuard.Config;

namespace DragonGuard.BLE
{
    /// <summary>
    /// Run via: DragonGuard.exe --pair
    /// Scans for nearby BLE devices and lets the user register their phone/tag
    /// as the owner proximity beacon. Saves MAC to agent config.
    /// </summary>
    public class BlePairingTool
    {
        private readonly Dictionary<string, (string name, short rssi)> _discovered = new();
        private BluetoothLEAdvertisementWatcher _watcher;

        public void Run()
        {
            Console.WriteLine("\n=== Dragon Guard — Owner Device Pairing ===\n");
            Console.WriteLine("Scanning for nearby Bluetooth devices...");
            Console.WriteLine("Make sure your phone's Bluetooth is ON and screen is unlocked.\n");

            _watcher = new BluetoothLEAdvertisementWatcher
            {
                ScanningMode = BluetoothLEScanningMode.Active
            };

            _watcher.Received += OnReceived;
            _watcher.Start();

            // Scan for 10 seconds
            Thread.Sleep(10_000);
            _watcher.Stop();

            if (_discovered.Count == 0)
            {
                Console.WriteLine("No BLE devices found. Ensure Bluetooth is enabled on this PC.");
                return;
            }

            Console.WriteLine($"\nFound {_discovered.Count} device(s):\n");

            var devices = new List<(string mac, string name, short rssi)>();
            int index = 1;

            foreach (var kvp in _discovered)
            {
                devices.Add((kvp.Key, kvp.Value.name, kvp.Value.rssi));
                Console.WriteLine($"  [{index}] {kvp.Value.name,-30} MAC: {kvp.Key,-20} RSSI: {kvp.Value.rssi} dBm");
                index++;
            }

            Console.Write("\nEnter number of YOUR device: ");
            if (!int.TryParse(Console.ReadLine(), out int choice) || choice < 1 || choice > devices.Count)
            {
                Console.WriteLine("Invalid selection.");
                return;
            }

            var selected = devices[choice - 1];
            Console.WriteLine($"\nRegistering: {selected.name} ({selected.mac})");

            var config = AgentConfig.Load();
            config.OwnerBleMacAddress = selected.mac;
            config.Save();

            Console.WriteLine("Owner device registered successfully.");
            Console.WriteLine("Restart the DragonGuard service to apply changes.\n");
        }

        private void OnReceived(
            BluetoothLEAdvertisementWatcher sender,
            BluetoothLEAdvertisementReceivedEventArgs args)
        {
            var mac = MacFromUlong(args.BluetoothAddress);
            var name = args.Advertisement?.LocalName ?? "Unknown Device";

            lock (_discovered)
            {
                // Update or add, keeping the strongest signal reading
                if (!_discovered.ContainsKey(mac) || args.RawSignalStrengthInDBm > _discovered[mac].rssi)
                    _discovered[mac] = (name, args.RawSignalStrengthInDBm);
            }
        }

        private static string MacFromUlong(ulong address)
        {
            var bytes = BitConverter.GetBytes(address);
            var taken = new List<byte>();
            for (int i = 5; i >= 0; i--) taken.Add(bytes[i]);
            return string.Join(":", taken.ConvertAll(b => b.ToString("X2")));
        }
    }
}
