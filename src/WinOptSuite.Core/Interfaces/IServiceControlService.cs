using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Interfaces;

public interface IServiceControlService
{
    ServiceStartupMode? GetStartupMode(string serviceName);
    void SetStartupMode(string serviceName, ServiceStartupMode mode, bool stopIfRunning = true);
}
