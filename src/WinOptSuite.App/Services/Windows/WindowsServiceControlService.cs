using System.Runtime.Versioning;
using System.ServiceProcess;
using Microsoft.Win32;
using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;

namespace WinOptSuite.App.Services.Windows;

[SupportedOSPlatform("windows")]
public sealed class WindowsServiceControlService : IServiceControlService
{
    public ServiceStartupMode? GetStartupMode(string serviceName)
    {
        using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = hklm.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{serviceName}", writable: false);
        if (key is null)
        {
            return null;
        }

        object? startObj = key.GetValue("Start");
        if (startObj is null)
        {
            return null;
        }

        int start = Convert.ToInt32(startObj);
        return Enum.IsDefined(typeof(ServiceStartupMode), start)
            ? (ServiceStartupMode)start
            : ServiceStartupMode.Manual;
    }

    public void SetStartupMode(string serviceName, ServiceStartupMode mode, bool stopIfRunning = true)
    {
        using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = hklm.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{serviceName}", writable: true)
            ?? throw new InvalidOperationException($"Service not found: {serviceName}");

        key.SetValue("Start", (int)mode, RegistryValueKind.DWord);

        if (stopIfRunning && mode != ServiceStartupMode.Automatic)
        {
            TryStopService(serviceName);
        }
    }

    private static void TryStopService(string serviceName)
    {
        try
        {
            using var sc = new ServiceController(serviceName);
            if (sc.Status == ServiceControllerStatus.Running || sc.Status == ServiceControllerStatus.StartPending)
            {
                sc.Stop();
                sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(5));
            }
        }
        catch
        {
            // Some protected/dependent services cannot be stopped live; startup type change still applies on reboot.
        }
    }
}
