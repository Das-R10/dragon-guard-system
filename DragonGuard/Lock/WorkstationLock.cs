using System;
using System.Runtime.InteropServices;

namespace DragonGuard.Lock
{
    /// <summary>
    /// Locks the Windows workstation via LockWorkStation Win32 API.
    /// This triggers the standard Windows lock screen — Windows Hello
    /// or password required to return. No auto-unlock path exists.
    /// </summary>
    public static class WorkstationLock
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool LockWorkStation();

        public static void Lock()
        {
            try
            {
                bool result = LockWorkStation();
                if (!result)
                {
                    int error = Marshal.GetLastWin32Error();
                    Logger.Error($"LockWorkStation failed. Win32 error: {error}");
                }
                else
                {
                    Logger.Info("Workstation locked successfully.");
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Lock exception: {ex.Message}");
            }
        }
    }
}
