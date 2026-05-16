using System;
using System.ServiceProcess;
using System.Threading.Tasks;

namespace DragonGuard.Launcher.Services
{
    /// <summary>
    /// Manages the DragonGuard Agent Windows service
    /// </summary>
    public class AgentService
    {
        private const string ServiceName = "DragonGuardAgent";

        public async Task<bool> IsRunningAsync()
        {
            try
            {
                using var service = new ServiceController(ServiceName);
                await Task.Run(() => service.Refresh());
                return service.Status == ServiceControllerStatus.Running;
            }
            catch
            {
                // Service doesn't exist or can't access
                return false;
            }
        }

        public void StartService()
        {
            try
            {
                using var service = new ServiceController(ServiceName);

                if (service.Status == ServiceControllerStatus.Stopped)
                {
                    service.Start();
                    service.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(30));
                }
            }
            catch (Exception)
            {
                throw;
            }
        }

        public void StopService()
        {
            try
            {
                using var service = new ServiceController(ServiceName);

                if (service.Status == ServiceControllerStatus.Running)
                {
                    service.Stop();
                    service.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(30));
                }
            }
            catch (Exception)
            {
                throw;
            }
        }

        public void RestartService()
        {
            StopService();
            System.Threading.Thread.Sleep(1000);
            StartService();
        }

        public ServiceControllerStatus? GetStatus()
        {
            try
            {
                using var service = new ServiceController(ServiceName);
                service.Refresh();
                return service.Status;
            }
            catch
            {
                return null;
            }
        }
    }
}
