using System;
using Microsoft.Win32;

namespace DragonGuard.Launcher.Services
{
    /// <summary>
    /// Manages DragonGuard configuration stored in Windows Registry
    /// </summary>
    public class RegistryConfig
    {
        private const string RegistryPath = @"SOFTWARE\DragonGuard";

        public string CompanyToken { get; set; } = string.Empty;
        public string ApiBaseUrl { get; set; } = "http://localhost:8000";
        public string DeviceId { get; set; } = string.Empty;
        public string OwnerBleMacAddress { get; set; } = string.Empty;
        public int? RssiThreshold { get; set; } = null;
        public string DeviceName { get; set; } = string.Empty;

        public static RegistryConfig Load()
        {
            var config = new RegistryConfig();

            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(RegistryPath);
                if (key != null)
                {
                    config.CompanyToken = key.GetValue("CompanyToken")?.ToString() ?? string.Empty;
                    config.ApiBaseUrl = key.GetValue("ApiBaseUrl")?.ToString() ?? "http://localhost:8000";
                    config.DeviceId = key.GetValue("DeviceId")?.ToString() ?? string.Empty;
                    config.OwnerBleMacAddress = key.GetValue("OwnerBleMacAddress")?.ToString() ?? string.Empty;
                    config.DeviceName = key.GetValue("DeviceName")?.ToString() ?? string.Empty;

                    var rssiStr = key.GetValue("RssiThreshold")?.ToString();
                    if (int.TryParse(rssiStr, out int rssi))
                    {
                        config.RssiThreshold = rssi;
                    }
                }
            }
            catch (Exception ex)
            {
                // Log error or handle it - for now, return defaults
                System.Diagnostics.Debug.WriteLine($"Registry load error: {ex.Message}");
            }

            // Generate DeviceId if not set
            if (string.IsNullOrEmpty(config.DeviceId))
            {
                config.DeviceId = Guid.NewGuid().ToString("N");
            }

            if (string.IsNullOrEmpty(config.DeviceName))
            {
                config.DeviceName = Environment.MachineName;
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

                if (!string.IsNullOrEmpty(ApiBaseUrl))
                    key.SetValue("ApiBaseUrl", ApiBaseUrl);

                if (!string.IsNullOrEmpty(DeviceId))
                    key.SetValue("DeviceId", DeviceId);

                if (!string.IsNullOrEmpty(OwnerBleMacAddress))
                    key.SetValue("OwnerBleMacAddress", OwnerBleMacAddress);

                if (!string.IsNullOrEmpty(DeviceName))
                    key.SetValue("DeviceName", DeviceName);

                if (RssiThreshold.HasValue)
                    key.SetValue("RssiThreshold", RssiThreshold.Value.ToString());
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Registry save error: {ex.Message}");
                throw;
            }
        }
    }
}
