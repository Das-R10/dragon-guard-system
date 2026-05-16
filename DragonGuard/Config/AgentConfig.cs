using System;
using System.Net;
using Microsoft.Win32;
using Newtonsoft.Json;

namespace DragonGuard.Config
{
    /// <summary>
    /// Agent configuration loaded from Windows Registry.
    /// Registry keys are written by the MSI installer using:
    ///   msiexec /i dragonguard.msi COMPANY_TOKEN=xxxx /quiet
    ///
    /// Registry path: HKLM\SOFTWARE\DragonGuard
    /// </summary>
    public class AgentConfig
    {
        private const string RegistryPath = @"SOFTWARE\DragonGuard";

        // Set by MSI at install time via COMPANY_TOKEN property
        public string CompanyToken { get; set; }

        // Generated on first run, unique per device
        public string DeviceId { get; set; }

        // Set by --pair tool
        public string OwnerBleMacAddress { get; set; }

        // Backend API URL — bundled mode uses localhost, cloud mode uses dragonguard.io
        public string ApiBaseUrl { get; set; } = "http://localhost:8000";

        // RSSI lock threshold in dBm. Default -70 (~2-3m).
        // IT can tune this per environment via registry.
        public int? RssiThreshold { get; set; }

        // Device display name (hostname by default)
        public string DeviceName { get; set; }

        public static AgentConfig Load()
        {
            var config = new AgentConfig();

            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(RegistryPath);

                if (key != null)
                {
                    config.CompanyToken = key.GetValue("CompanyToken")?.ToString();
                    config.DeviceId = key.GetValue("DeviceId")?.ToString();
                    config.OwnerBleMacAddress = key.GetValue("OwnerBleMacAddress")?.ToString();
                    config.ApiBaseUrl = key.GetValue("ApiBaseUrl")?.ToString() ?? config.ApiBaseUrl;
                    config.DeviceName = key.GetValue("DeviceName")?.ToString() ?? Dns.GetHostName();

                    var rssiStr = key.GetValue("RssiThreshold")?.ToString();
                    if (int.TryParse(rssiStr, out int rssi))
                        config.RssiThreshold = rssi;
                }

                // Generate DeviceId if not set (first run)
                if (string.IsNullOrEmpty(config.DeviceId))
                {
                    config.DeviceId = Guid.NewGuid().ToString("N");
                    config.DeviceName = Dns.GetHostName();
                    config.Save();
                    Logger.Info($"Generated new DeviceId: {config.DeviceId}");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Config load error: {ex.Message}");
            }

            return config;
        }

        public void Save()
        {
            try
            {
                using var key = Registry.LocalMachine.CreateSubKey(RegistryPath);
                if (key == null) return;

                if (!string.IsNullOrEmpty(CompanyToken))
                    key.SetValue("CompanyToken", CompanyToken);

                if (!string.IsNullOrEmpty(DeviceId))
                    key.SetValue("DeviceId", DeviceId);

                if (!string.IsNullOrEmpty(OwnerBleMacAddress))
                    key.SetValue("OwnerBleMacAddress", OwnerBleMacAddress);

                if (!string.IsNullOrEmpty(ApiBaseUrl))
                    key.SetValue("ApiBaseUrl", ApiBaseUrl);

                if (!string.IsNullOrEmpty(DeviceName))
                    key.SetValue("DeviceName", DeviceName);

                if (RssiThreshold.HasValue)
                    key.SetValue("RssiThreshold", RssiThreshold.Value);
            }
            catch (Exception ex)
            {
                Logger.Error($"Config save error: {ex.Message}");
            }
        }
    }
}
