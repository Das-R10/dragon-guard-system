using System;
using System.ServiceProcess;
using System.Runtime.InteropServices;

namespace DragonGuard
{
    internal static class Program
    {
        [DllImport("kernel32.dll")]
        private static extern bool AllocConsole();

        static void Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--console")
            {
                AllocConsole();
                Console.WriteLine("[DragonGuard] Running in console mode for debugging...");
                var svc = new DragonGuardService();
                svc.StartDebug();
                Console.WriteLine("[DragonGuard] Press any key to stop...");
                Console.ReadKey();
                svc.StopDebug();
                return;
            }

            if (args.Length > 0 && args[0] == "--pair")
            {
                AllocConsole();
                var pairer = new BLE.BlePairingTool();
                pairer.Run();
                return;
            }

            ServiceBase[] servicesToRun = { new DragonGuardService() };
            ServiceBase.Run(servicesToRun);
        }
    }
}

