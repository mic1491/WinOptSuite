using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Principal;

namespace WinOptSuite.App.Services.Windows;

[SupportedOSPlatform("windows")]
public static class ElevationHelper
{
    public static bool IsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public static bool RestartAsAdministrator(string extraArgs = "")
    {
        try
        {
            string? exePath = System.Windows.Forms.Application.ExecutablePath;
            if (string.IsNullOrEmpty(exePath))
            {
                return false;
            }

            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = extraArgs,
                UseShellExecute = true,
                Verb = "runas"
            };
            Process.Start(psi);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
