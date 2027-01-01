using System.Runtime.Versioning;
using System.Security;
using WinOptSuite.Core.Interfaces;

namespace WinOptSuite.App.Services.Windows;

[SupportedOSPlatform("windows")]
public sealed class WindowsAutostartTaskService : IAutostartTaskService
{
    public const string TaskName = "WinOptSuiteTray";

    public bool IsRegistered()
    {
        try
        {
            var res = HiddenProcessRunner.RunAsync("schtasks.exe", $"/Query /TN \"{TaskName}\"", timeoutMs: 5000).GetAwaiter().GetResult();
            return res.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> SetEnabledAsync(bool enabled, string executablePath, bool runElevatedIfAdmin, CancellationToken cancellationToken = default)
    {
        if (!enabled)
        {
            var del = await HiddenProcessRunner.RunAsync("schtasks.exe", $"/Delete /TN \"{TaskName}\" /F", timeoutMs: 10000, cancellationToken: cancellationToken);
            return del.ExitCode == 0 || !IsRegistered();
        }

        string safeExe = SecurityElement.Escape(executablePath) ?? executablePath;
        string userId = SecurityElement.Escape($"{Environment.UserDomainName}\\{Environment.UserName}") ?? Environment.UserName;
        string runLevel = runElevatedIfAdmin ? "HighestAvailable" : "LeastPrivilege";

        string xml = $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <UserId>{userId}</UserId>
                </LogonTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <UserId>{userId}</UserId>
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>{runLevel}</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>true</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <Hidden>true</Hidden>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>{safeExe}</Command>
                  <Arguments>--tray</Arguments>
                </Exec>
              </Actions>
            </Task>
            """;

        string tempXml = Path.Combine(Path.GetTempPath(), $"WinOptSuiteTask_{Guid.NewGuid():N}.xml");
        try
        {
            await File.WriteAllTextAsync(tempXml, xml, System.Text.Encoding.Unicode, cancellationToken);
            var res = await HiddenProcessRunner.RunAsync("schtasks.exe", $"/Create /TN \"{TaskName}\" /XML \"{tempXml}\" /F", timeoutMs: 10000, cancellationToken: cancellationToken);
            return res.ExitCode == 0;
        }
        finally
        {
            try
            {
                if (File.Exists(tempXml)) File.Delete(tempXml);
            }
            catch
            {
                // Ignore temp cleanup failure.
            }
        }
    }
}
