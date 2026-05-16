using System;
using System.Diagnostics;

namespace DragonGuard
{
    /// <summary>
    /// Writes to Windows Event Log under source "DragonGuard".
    /// IT admins can view logs in Event Viewer → Application.
    /// Also writes to console when running in debug mode.
    /// </summary>
    public static class Logger
    {
        private const string Source = "DragonGuard";
        private const string LogName = "Application";

        static Logger()
        {
            try
            {
                if (!EventLog.SourceExists(Source))
                    EventLog.CreateEventSource(Source, LogName);
            }
            catch
            {
                // May fail without admin rights in debug mode — that's fine
            }
        }

        public static void Info(string message)
        {
            Write(message, EventLogEntryType.Information);
        }

        public static void Warn(string message)
        {
            Write(message, EventLogEntryType.Warning);
        }

        public static void Error(string message)
        {
            Write(message, EventLogEntryType.Error);
        }

        private static void Write(string message, EventLogEntryType type)
        {
            var timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
            var formatted = $"[{timestamp}] [{type}] {message}";

            Console.WriteLine(formatted);

            try
            {
                EventLog.WriteEntry(Source, message, type);
            }
            catch
            {
                // Silently ignore Event Log write failures
            }
        }
    }
}
