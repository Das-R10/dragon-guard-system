using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth;
using DragonGuard.Config;

namespace DragonGuard.BLE
{
    /// <summary>
    /// Upgraded BLE Proximity Monitor with:
    ///   - Weighted rolling RSSI average (smooths out signal noise)
    ///   - Confidence score (0.0–1.0) that decays/recovers gradually
    ///   - Last-seen timeout (resilient to phone BLE throttling when screen off)
    ///   - Dynamic RSSI floor (auto-calibrates to environment on startup)
    ///   - Lock hysteresis (different thresholds for lock vs presence)
    ///   - Lock confirmation timer (won't lock on momentary interference)
    ///
    /// Why confidence instead of raw RSSI:
    ///   Raw RSSI is too volatile. One bad reading from body absorption,
    ///   pocket shielding, or 2.4GHz interference causes a false lock.
    ///   Confidence smooths this — the score must SUSTAIN below threshold
    ///   for several seconds before locking, not just spike once.
    ///
    /// Why last-seen timeout instead of missed-scan count:
    ///   iOS/Android throttle BLE advertisements when screen is off —
    ///   intervals can jump from 100ms to 5-10 seconds. Counting missed
    ///   scans will false-fire. Measuring elapsed time is resilient to this.
    /// </summary>
    public class BleProximityMonitor
    {
        // ── Events ────────────────────────────────────────────────────────────
        public event Action OnOwnerDeparted;
        public event Action OnOwnerReturned;

        // ── Thresholds ────────────────────────────────────────────────────────
        // Hysteresis: lock fires at a lower RSSI than the "present" recovery.
        // This prevents rapid oscillation at the boundary edge.
        // If you're getting false locks, raise LockThresholdOffset (e.g. 12 → 18).
        // If detection is too slow, lower GracePeriodSeconds (e.g. 8 → 5).
        private const int    LockThresholdOffset       = 15;  // dBm below calibrated median
        private const int    PresentThresholdOffset     = 5;   // dBm below calibrated median
        private const int    RssiWindowSize             = 6;   // Rolling average window
        private const double ConfidenceGainPerRead      = 0.25; // How fast confidence recovers
        private const double ConfidenceDecayPerTick     = 0.08; // How fast confidence decays (per 2s tick)
        private const double LockConfidenceThreshold    = 0.20; // Lock when confidence drops here
        private const double PresentConfidenceThreshold = 0.50; // Consider present above here
        private const int    GracePeriodSeconds         = 8;   // Wait this long before decaying
        private const int    LockConfirmationSeconds    = 6;   // Confidence must sustain low for this long
        private const int    CalibrationReadingsNeeded  = 10;  // Readings before dynamic floor is set

        // ── State ─────────────────────────────────────────────────────────────
        private readonly AgentConfig _config;
        private BluetoothLEAdvertisementWatcher _watcher;
        private CancellationTokenSource _cts;

        private readonly Queue<short> _rssiWindow         = new Queue<short>();
        private readonly List<short>  _calibrationReadings = new List<short>();

        private double   _confidence                    = 1.0;
        private bool     _ownerPresent                  = true;
        private bool     _calibrated                    = false;
        private int      _dynamicLockFloor;
        private int      _dynamicPresentFloor;
        private DateTime _lastStrongSignal              = DateTime.UtcNow;
        private DateTime _confidenceBelowThresholdSince = DateTime.MaxValue;

        private readonly object _stateLock = new object();

        public BleProximityMonitor(AgentConfig config)
        {
            _config = config;
            // Default floors until calibration completes
            _dynamicLockFloor    = (config.RssiThreshold ?? -70) - LockThresholdOffset + 15;
            _dynamicPresentFloor = (config.RssiThreshold ?? -70) - PresentThresholdOffset + 15;
        }

        // ── Public ────────────────────────────────────────────────────────────

        public void Start()
        {
            if (string.IsNullOrEmpty(_config.OwnerBleMacAddress))
            {
                Logger.Warn("No owner BLE MAC configured. Run: DragonGuard.exe --pair");
                return;
            }

            _cts = new CancellationTokenSource();

            // No signal filter on the watcher — we want all readings including
            // weak ones so calibration and rolling average get full picture.
            _watcher = new BluetoothLEAdvertisementWatcher
            {
                ScanningMode = BluetoothLEScanningMode.Active
            };

            _watcher.Received += OnAdvertisementReceived;
            _watcher.Stopped  += OnWatcherStopped;
            _watcher.Start();

            Task.Run(() => ConfidenceDecayLoop(_cts.Token));

            Logger.Info("BLE monitor v2 started (confidence model)");
            Logger.Info($"Watching for: {_config.OwnerBleMacAddress}");
            Logger.Info($"Calibrating on first {CalibrationReadingsNeeded} readings...");
        }

        public void Stop()
        {
            _cts?.Cancel();
            _watcher?.Stop();
            Logger.Info("BLE monitor stopped.");
        }

        // Expose telemetry for heartbeat payload
        public double GetConfidence()   { lock (_stateLock) { return _confidence; } }
        public bool   IsCalibrated()    { lock (_stateLock) { return _calibrated; } }
        public short  GetSmoothedRssi()
        {
            lock (_stateLock)
            {
                return _rssiWindow.Count == 0
                    ? (short)-100
                    : (short)_rssiWindow.Average(r => (double)r);
            }
        }

        // ── Advertisement Handler ─────────────────────────────────────────────

        private void OnAdvertisementReceived(
            BluetoothLEAdvertisementWatcher sender,
            BluetoothLEAdvertisementReceivedEventArgs args)
        {
            if (!string.Equals(MacFromUlong(args.BluetoothAddress),
                               _config.OwnerBleMacAddress,
                               StringComparison.OrdinalIgnoreCase))
                return;

            var rssi = args.RawSignalStrengthInDBm;

            lock (_stateLock)
            {
                // ── Step 1: Calibration phase ─────────────────────────────────
                // Collect N readings while owner is sitting at their desk.
                // This auto-tunes the lock threshold to THIS specific environment
                // rather than using a one-size-fits-all value.
                if (!_calibrated)
                {
                    _calibrationReadings.Add(rssi);
                    Logger.Info($"Calibrating {_calibrationReadings.Count}/{CalibrationReadingsNeeded}: {rssi} dBm");

                    if (_calibrationReadings.Count >= CalibrationReadingsNeeded)
                    {
                        var sorted = _calibrationReadings.OrderBy(r => r).ToList();
                        var median = sorted[sorted.Count / 2];

                        // Lock floor = median minus offset. If you typically see -45 dBm
                        // at your desk, lock threshold becomes -60 dBm.
                        _dynamicLockFloor    = median - LockThresholdOffset;
                        _dynamicPresentFloor = median - PresentThresholdOffset;

                        // Clamp to sane bounds
                        _dynamicLockFloor    = Math.Max(-82, Math.Min(-45, _dynamicLockFloor));
                        _dynamicPresentFloor = Math.Max(-75, Math.Min(-35, _dynamicPresentFloor));

                        _calibrated = true;
                        Logger.Info($"Calibration done. Median: {median} dBm | Lock floor: {_dynamicLockFloor} dBm | Present floor: {_dynamicPresentFloor} dBm");
                    }
                    return;
                }

                // ── Step 2: Rolling average ───────────────────────────────────
                // Smooth out single-reading spikes caused by interference,
                // body absorption, or momentary pocket shielding.
                _rssiWindow.Enqueue(rssi);
                if (_rssiWindow.Count > RssiWindowSize)
                    _rssiWindow.Dequeue();

                var smoothed = (short)_rssiWindow.Average(r => (double)r);

                // ── Step 3: Update confidence ─────────────────────────────────
                if (smoothed >= _dynamicLockFloor)
                {
                    // Signal is above lock floor — owner likely present
                    _lastStrongSignal = DateTime.UtcNow;
                    _confidence = Math.Min(1.0, _confidence + ConfidenceGainPerRead);
                    _confidenceBelowThresholdSince = DateTime.MaxValue;

                    // Signal recovery — owner returned
                    if (!_ownerPresent && smoothed >= _dynamicPresentFloor)
                    {
                        _ownerPresent = true;
                        Logger.Info($"Owner returned. Smoothed RSSI: {smoothed} dBm | Confidence: {_confidence:F2}");
                        OnOwnerReturned?.Invoke();
                    }
                }
                else
                {
                    // Weak signal — could be pocket, body-turn, or distance.
                    // Don't aggressively decay here. Let the time-based decay
                    // loop handle it. A single weak reading ≠ owner left.
                    Logger.Info($"Weak signal: {rssi} dBm (smoothed: {smoothed} dBm) confidence: {_confidence:F2}");
                }
            }
        }

        // ── Confidence Decay Loop ─────────────────────────────────────────────

        /// <summary>
        /// Ticks every 2 seconds. Only decays confidence after the grace period
        /// has elapsed with no strong signal. This tolerates phone BLE throttling
        /// (where advertisements can pause for 5-10s when screen is off) without
        /// triggering false locks.
        ///
        /// Lock sequence:
        ///   1. No strong signal for GracePeriodSeconds  → start decaying
        ///   2. Confidence decays below LockConfidenceThreshold → start timer
        ///   3. Confidence sustains below threshold for LockConfirmationSeconds → LOCK
        ///
        /// Three separate gates means a single blip can never cause a false lock.
        /// </summary>
        private async Task ConfidenceDecayLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(2000, ct);

                lock (_stateLock)
                {
                    if (!_calibrated) continue;

                    var absent = (DateTime.UtcNow - _lastStrongSignal).TotalSeconds;

                    if (absent <= GracePeriodSeconds)
                    {
                        // Within grace period — signal is recent enough, don't panic
                        _confidenceBelowThresholdSince = DateTime.MaxValue;
                        continue;
                    }

                    // Past grace period — decay confidence
                    _confidence = Math.Max(0.0, _confidence - ConfidenceDecayPerTick);

                    Logger.Info($"Signal absent {absent:F0}s | Confidence: {_confidence:F2} | Owner present: {_ownerPresent}");

                    // Gate 1: Has confidence just dropped below lock threshold?
                    if (_confidence < LockConfidenceThreshold &&
                        _confidenceBelowThresholdSince == DateTime.MaxValue)
                    {
                        _confidenceBelowThresholdSince = DateTime.UtcNow;
                        Logger.Warn($"Confidence below {LockConfidenceThreshold}. Lock confirmation starting...");
                    }

                    // Gate 2: Has confidence been below threshold long enough?
                    if (_ownerPresent &&
                        _confidence < LockConfidenceThreshold &&
                        _confidenceBelowThresholdSince != DateTime.MaxValue &&
                        (DateTime.UtcNow - _confidenceBelowThresholdSince).TotalSeconds >= LockConfirmationSeconds)
                    {
                        _ownerPresent = false;
                        Logger.Warn($"LOCK TRIGGERED — confidence: {_confidence:F2} | absent: {absent:F0}s");
                        OnOwnerDeparted?.Invoke();
                    }

                    // If signal recovers past grace
                    if (_confidence >= PresentConfidenceThreshold)
                        _confidenceBelowThresholdSince = DateTime.MaxValue;
                }
            }
        }

        // ── BLE Watcher Recovery ──────────────────────────────────────────────

        private void OnWatcherStopped(
            BluetoothLEAdvertisementWatcher sender,
            BluetoothLEAdvertisementWatcherStoppedEventArgs args)
        {
            if (_cts?.IsCancellationRequested == false)
            {
                Logger.Warn($"BLE watcher stopped (error: {args.Error}). Restarting in 5s...");
                Task.Delay(5000).ContinueWith(_ =>
                {
                    if (_cts?.IsCancellationRequested == false)
                    {
                        try   { _watcher?.Start(); Logger.Info("BLE watcher restarted."); }
                        catch (Exception ex) { Logger.Error($"Watcher restart failed: {ex.Message}"); }
                    }
                });
            }
        }

        // ── Utility ───────────────────────────────────────────────────────────

        private static string MacFromUlong(ulong address)
        {
            var bytes = BitConverter.GetBytes(address);
            var parts = new List<string>();
            for (int i = 5; i >= 0; i--)
                parts.Add(bytes[i].ToString("X2"));
            return string.Join(":", parts);
        }
    }
}