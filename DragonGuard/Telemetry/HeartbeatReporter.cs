using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using DragonGuard.Config;

namespace DragonGuard.Telemetry
{
    public enum EventType
    {
        Heartbeat,
        ProximityLock,
        OwnerReturned,
        AgentStarted,
        AgentStopped,
        BleWatcherError
    }

    public class AgentEvent
    {
        public string DeviceId { get; set; }
        public EventType EventType { get; set; }
        public DateTime Timestamp { get; set; }
        public string Details { get; set; }
    }

    /// <summary>
    /// Sends heartbeats and security events to the Dragon Guard backend API.
    /// All requests authenticated via CompanyToken in Authorization header.
    /// Zero file data transmitted — only telemetry (device ID, event type, timestamp).
    /// </summary>
    public class HeartbeatReporter
    {
        private readonly AgentConfig _config;
        private static readonly HttpClient _http = new HttpClient();

        public HeartbeatReporter(AgentConfig config)
        {
            _config = config;
            _http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", config.CompanyToken);
            _http.Timeout = TimeSpan.FromSeconds(10);
        }

        public async Task SendAsync()
        {
            var payload = new
            {
                device_id = _config.DeviceId,
                device_name = _config.DeviceName,
                event_type = "heartbeat",
                timestamp = DateTime.UtcNow,
                agent_version = GetVersion()
            };

            await PostAsync("/agent/heartbeat", payload);
        }

        public async Task SendEventAsync(AgentEvent evt)
        {
            var payload = new
            {
                device_id = evt.DeviceId,
                device_name = _config.DeviceName,
                event_type = evt.EventType.ToString().ToLowerInvariant(),
                timestamp = evt.Timestamp,
                details = evt.Details,
                agent_version = GetVersion()
            };

            await PostAsync("/agent/events", payload);
        }

        private async Task PostAsync(string endpoint, object payload)
        {
            try
            {
                var json = JsonConvert.SerializeObject(payload);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var url = $"{_config.ApiBaseUrl}{endpoint}";

                var response = await _http.PostAsync(url, content);

                if (!response.IsSuccessStatusCode)
                {
                    Logger.Warn($"Backend returned {(int)response.StatusCode} for {endpoint}");
                }
            }
            catch (TaskCanceledException)
            {
                Logger.Warn($"Request to {endpoint} timed out. Will retry on next interval.");
            }
            catch (HttpRequestException ex)
            {
                Logger.Warn($"Network error for {endpoint}: {ex.Message}");
            }
            catch (Exception ex)
            {
                Logger.Error($"Unexpected error in PostAsync: {ex.Message}");
            }
        }

        private static string GetVersion()
        {
            return System.Reflection.Assembly
                .GetExecutingAssembly()
                .GetName()
                .Version?
                .ToString() ?? "1.0.0";
        }
    }
}
