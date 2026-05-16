using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;

namespace DragonGuard.Launcher
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        private const string MutexName = "DragonGuardLauncher";
        private Mutex? _mutex;

        protected override void OnStartup(StartupEventArgs e)
        {
            // Prevent multiple instances
            _mutex = new Mutex(true, MutexName, out bool createdNew);

            if (!createdNew)
            {
                // Bring existing instance to front
                BringExistingInstanceToFront();
                Shutdown();
                return;
            }

            base.OnStartup(e);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _mutex?.ReleaseMutex();
            _mutex?.Dispose();
            base.OnExit(e);
        }

        private void BringExistingInstanceToFront()
        {
            var currentProcess = Process.GetCurrentProcess();
            foreach (var process in Process.GetProcessesByName(currentProcess.ProcessName))
            {
                if (process.Id != currentProcess.Id)
                {
                    try
                    {
                        // Try to bring to front using Win32 (simplified)
                        var hwnd = process.MainWindowHandle;
                        if (hwnd != IntPtr.Zero)
                        {
                            // Could use Win32 ShowWindow here
                        }
                    }
                    catch { }
                    break;
                }
            }
        }
    }
}
