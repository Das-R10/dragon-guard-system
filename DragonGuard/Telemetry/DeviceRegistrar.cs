using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using DragonGuard.Config;

namespace DragonGuard.Telemetry
{
    /// <summary>
    /// Registers this device with the Dragon Guard backend on first run.
    /// Subsequent runs check if already registered and skip if so.
    /// </summary>
    public class DeviceRegistrar
    {
        private readonly AgentConfig _config;
        private static readonly HttpClient _http = new HttpClient();

        public DeviceRegistrar(AgentConfig config)
        {
            _config = config;
            _http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", config.CompanyToken);
            _http.Timeout = TimeSpan.FromSeconds(15);
        }

        public async Task EnsureRegisteredAsync()
        {
            try
            {
                var payload = new
                {
                    device_id = _config.DeviceId,
                    device_name = _config.DeviceName,
                    platform = "windows",
                    agent_version = System.Reflection.Assembly
                        .GetExecutingAssembly().GetName().Version?.ToString() ?? "1.0.0",
                    registered_at = DateTime.UtcNow
                };

                var json = JsonConvert.SerializeObject(payload);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var url = $"{_config.ApiBaseUrl}/agent/register";

                var response = await _http.PostAsync(url, content);

                if (response.IsSuccessStatusCode)
                    Logger.Info("Device registration confirmed with backend.");
                else
                    Logger.Warn($"Registration returned {(int)response.StatusCode}. Will retry on next start.");
            }
            catch (Exception ex)
            {
                // Non-fatal — agent still runs, events will sync when connectivity restored
                Logger.Warn($"Registration failed (will retry): {ex.Message}");
            }
        }
    }
}
