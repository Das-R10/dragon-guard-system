using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace DragonGuard.Launcher.Services
{
    /// <summary>
    /// HTTP client for communicating with DragonGuard backend API
    /// </summary>
    public class BackendClient
    {
        private static readonly HttpClient _httpClient = new HttpClient();
        private string _baseUrl = "http://localhost:8000";
        private string? _token;

        public BackendClient()
        {
            _httpClient.Timeout = TimeSpan.FromSeconds(10);
        }

        public void SetCredentials(string baseUrl, string token)
        {
            _baseUrl = baseUrl.TrimEnd('/');
            _token = token;
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        public async Task<bool> HealthCheckAsync()
        {
            try
            {
                var response = await _httpClient.GetAsync($"{_baseUrl}/health");
                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        public async Task<(bool Success, string? Token, string? QrUrl, string? Error)> RequestPairingTokenAsync(string deviceId)
        {
            try
            {
                var payload = new
                {
                    device_id = deviceId
                };

                var json = JsonConvert.SerializeObject(payload);
                var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

                var response = await _httpClient.PostAsync($"{_baseUrl}/pairing/request", content);

                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    return (false, null, null, $"Server error: {response.StatusCode} - {errorContent}");
                }

                var responseContent = await response.Content.ReadAsStringAsync();
                var pairingResponse = JsonConvert.DeserializeObject<PairingTokenResponse>(responseContent);

                if (pairingResponse == null)
                {
                    return (false, null, null, "Invalid response from server");
                }

                return (true, pairingResponse.Token, pairingResponse.QrUrl, null);
            }
            catch (HttpRequestException ex)
            {
                return (false, null, null, $"Cannot connect to backend: {ex.Message}. Ensure the backend is running at {_baseUrl}");
            }
            catch (TaskCanceledException)
            {
                return (false, null, null, "Connection timed out. Please check the backend URL.");
            }
            catch (Exception ex)
            {
                return (false, null, null, $"Error: {ex.Message}");
            }
        }

        public async Task<(bool Success, string? Status, string? MacAddress, string? Error)> GetPairingStatusAsync(string token)
        {
            try
            {
                var response = await _httpClient.GetAsync($"{_baseUrl}/pairing/status/{token}");

                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    return (false, null, null, $"Server error: {response.StatusCode}");
                }

                var responseContent = await response.Content.ReadAsStringAsync();
                var statusResponse = JsonConvert.DeserializeObject<PairingStatusResponse>(responseContent);

                return (true, statusResponse?.Status, statusResponse?.PhoneMacAddress, null);
            }
            catch (Exception ex)
            {
                return (false, null, null, $"Error checking status: {ex.Message}");
            }
        }

        public async Task<ValidationResult> ValidateTokenAsync(string baseUrl, string token)
        {
            try
            {
                using var tempClient = new HttpClient();
                tempClient.Timeout = TimeSpan.FromSeconds(10);
                tempClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                // Try to register a test device to validate token
                var payload = new
                {
                    device_id = $"test_{Guid.NewGuid():N}",
                    device_name = "Test Device",
                    agent_version = "1.0.0"
                };

                var json = JsonConvert.SerializeObject(payload);
                var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

                var response = await tempClient.PostAsync($"{baseUrl}/agent/register", content);

                if (response.IsSuccessStatusCode)
                {
                    return new ValidationResult { Success = true };
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                return new ValidationResult
                {
                    Success = false,
                    ErrorMessage = $"Invalid token or server error: {response.StatusCode}"
                };
            }
            catch (HttpRequestException ex)
            {
                return new ValidationResult
                {
                    Success = false,
                    ErrorMessage = $"Cannot connect to server: {ex.Message}"
                };
            }
            catch (TaskCanceledException)
            {
                return new ValidationResult
                {
                    Success = false,
                    ErrorMessage = "Connection timed out. Please check the backend URL."
                };
            }
            catch (Exception ex)
            {
                return new ValidationResult
                {
                    Success = false,
                    ErrorMessage = $"Error: {ex.Message}"
                };
            }
        }

        public async Task<DeviceStatus?> GetDeviceStatusAsync(string deviceId)
        {
            try
            {
                var response = await _httpClient.GetAsync($"{_baseUrl}/dashboard/devices");
                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();
                    // Parse and find device
                }
                return null;
            }
            catch
            {
                return null;
            }
        }
    }

    public class ValidationResult
    {
        public bool Success { get; set; }
        public string? ErrorMessage { get; set; }
    }

    public class DeviceStatus
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool Online { get; set; }
        public bool IsFrozen { get; set; }
        public DateTime? LastHeartbeat { get; set; }
    }

    public class PairingTokenResponse
    {
        [JsonProperty("token")]
        public string Token { get; set; } = string.Empty;

        [JsonProperty("qr_url")]
        public string QrUrl { get; set; } = string.Empty;

        [JsonProperty("expires_in")]
        public int ExpiresIn { get; set; }
    }

    public class PairingStatusResponse
    {
        [JsonProperty("status")]
        public string Status { get; set; } = string.Empty;

        [JsonProperty("phone_mac_address")]
        public string PhoneMacAddress { get; set; } = string.Empty;
    }
}
