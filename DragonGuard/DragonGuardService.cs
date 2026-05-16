using System;
using System.ServiceProcess;
using System.Timers;
using System.Threading.Tasks;
using DragonGuard.BLE;
using DragonGuard.Lock;
using DragonGuard.Telemetry;
using DragonGuard.Config;

namespace DragonGuard
{
    public class DragonGuardService : ServiceBase
    {
        private BleProximityMonitor _bleMonitor;
        private HeartbeatReporter _heartbeat;
        private AgentConfig _config;
        private Timer _heartbeatTimer;

        public DragonGuardService()
        {
            ServiceName = "DragonGuardAgent";
            CanStop = true;
            CanPauseAndContinue = false;
            AutoLog = true;
        }

        protected override void OnStart(string[] args)
        {
            Task.Run(() => Initialize());
        }

        protected override void OnStop()
        {
            Shutdown();
        }

        // Called in console debug mode
        public void StartDebug() => Task.Run(() => Initialize()).Wait(3000);
        public void StopDebug() => Shutdown();

        private void Initialize()
        {
            try
            {
                Logger.Info("DragonGuard Agent starting...");

                // Load config (token injected at MSI install time)
                _config = AgentConfig.Load();

                if (string.IsNullOrEmpty(_config.CompanyToken))
                {
                    Logger.Error("No COMPANY_TOKEN found. Agent will not start.");
                    Stop();
                    return;
                }

                Logger.Info($"Agent initialized. Device ID: {_config.DeviceId}");

                // Register device with backend on first run
                var registrar = new DeviceRegistrar(_config);
                registrar.EnsureRegisteredAsync().GetAwaiter().GetResult();

                // Start BLE proximity monitor
                _bleMonitor = new BleProximityMonitor(_config);
                _bleMonitor.OnOwnerDeparted += HandleOwnerDeparted;
                _bleMonitor.OnOwnerReturned += HandleOwnerReturned;
                _bleMonitor.Start();

                // Start heartbeat (every 60s)
                _heartbeat = new HeartbeatReporter(_config);
                _heartbeatTimer = new Timer(60_000);
                _heartbeatTimer.Elapsed += async (s, e) => await _heartbeat.SendAsync();
                _heartbeatTimer.AutoReset = true;
                _heartbeatTimer.Start();

                // Send initial heartbeat
                Task.Run(() => _heartbeat.SendAsync());

                Logger.Info("DragonGuard Agent running. Monitoring proximity...");
            }
            catch (Exception ex)
            {
                Logger.Error($"Initialization failed: {ex.Message}");
                Stop();
            }
        }

        private void HandleOwnerDeparted()
        {
            Logger.Info("Owner departed — locking workstation.");
            WorkstationLock.Lock();

            var evt = new AgentEvent
            {
                DeviceId = _config.DeviceId,
                EventType = EventType.ProximityLock,
                Timestamp = DateTime.UtcNow,
                Details = "Owner BLE signal lost — workstation locked automatically."
            };

            Task.Run(() => _heartbeat.SendEventAsync(evt));
        }

        private void HandleOwnerReturned()
        {
            // We DO NOT auto-unlock — Windows Hello / password required.
            // We just log the return event for audit purposes.
            Logger.Info("Owner returned. Windows Hello/Password required to unlock.");

            var evt = new AgentEvent
            {
                DeviceId = _config.DeviceId,
                EventType = EventType.OwnerReturned,
                Timestamp = DateTime.UtcNow,
                Details = "Owner BLE signal re-detected. Manual authentication required."
            };

            Task.Run(() => _heartbeat.SendEventAsync(evt));
        }

        private void Shutdown()
        {
            Logger.Info("DragonGuard Agent stopping...");
            _heartbeatTimer?.Stop();
            _heartbeatTimer?.Dispose();
            _bleMonitor?.Stop();
            Logger.Info("DragonGuard Agent stopped.");
        }
    }
}
