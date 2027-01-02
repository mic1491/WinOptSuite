using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.Versioning;
using System.ServiceProcess;
using System.Text;
using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;

namespace WinOptSuite.App.Services.Windows;

[SupportedOSPlatform("windows")]
public sealed class WindowsMaintenanceService : IMaintenanceService
{
    public async Task<(bool Succeeded, string Summary)> ResetWindowsUpdateCacheAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!ElevationHelper.IsAdministrator())
        {
            return (false, "Administrator privileges required.");
        }

        return await Task.Run(() =>
        {
            string[] services = { "wuauserv", "bits" };
            foreach (var name in services)
            {
                progress?.Report($"Stopping service: {name}...");
                TryStopService(name);
            }

            string downloadDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SoftwareDistribution", "Download");
            int deleted = 0, skipped = 0;

            if (Directory.Exists(downloadDir))
            {
                progress?.Report($"Cleaning {downloadDir}...");
                foreach (var file in Directory.EnumerateFiles(downloadDir, "*", SearchOption.AllDirectories))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try { File.Delete(file); deleted++; }
                    catch { skipped++; }
                }

                foreach (var dir in Directory.EnumerateDirectories(downloadDir, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try { if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); }
                    catch { }
                }
            }

            foreach (var name in Enumerable.Reverse(services))
            {
                progress?.Report($"Starting service: {name}...");
                TryStartService(name);
            }

            string msg = $"Windows Update cache reset complete (deleted {deleted} files, skipped {skipped}).";
            progress?.Report(msg);
            return (true, msg);
        }, cancellationToken);
    }

    public async Task<(bool Succeeded, string Summary)> ApplyDnsPresetAsync(
        DnsPreset preset,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!ElevationHelper.IsAdministrator())
        {
            return (false, "Administrator privileges required.");
        }

        var activeInterfaces = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up
                && n.NetworkInterfaceType is not NetworkInterfaceType.Loopback and not NetworkInterfaceType.Tunnel)
            .Select(n => n.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (activeInterfaces.Count == 0)
        {
            return (false, "No active network adapters found.");
        }

        var (primary, secondary) = preset switch
        {
            DnsPreset.Cloudflare => ("1.1.1.1", "1.0.0.1"),
            DnsPreset.Google => ("8.8.8.8", "8.8.4.4"),
            DnsPreset.Quad9 => ("9.9.9.9", "149.112.112.112"),
            _ => ("", "")
        };

        int ok = 0;
        foreach (var iface in activeInterfaces)
        {
            string safeName = iface.Replace("\"", "");
            if (preset == DnsPreset.AutomaticDhcp)
            {
                progress?.Report($"[{safeName}] Restoring automatic DHCP DNS...");
                var res = await HiddenProcessRunner.RunAsync("netsh", $"interface ip set dns name=\"{safeName}\" source=dhcp", cancellationToken: cancellationToken);
                if (res.ExitCode == 0) ok++;
                else progress?.Report($"[{safeName}] {res.StdOut.Trim()} {res.StdErr.Trim()}");
            }
            else
            {
                progress?.Report($"[{safeName}] Setting DNS -> {primary}, {secondary}...");
                var r1 = await HiddenProcessRunner.RunAsync("netsh", $"interface ip set dns name=\"{safeName}\" static {primary} primary", cancellationToken: cancellationToken);
                var r2 = await HiddenProcessRunner.RunAsync("netsh", $"interface ip add dns name=\"{safeName}\" {secondary} index=2", cancellationToken: cancellationToken);
                if (r1.ExitCode == 0 && r2.ExitCode == 0) ok++;
                else progress?.Report($"[{safeName}] {r1.StdOut.Trim()} {r2.StdOut.Trim()}");
            }
        }

        await FlushDnsCacheAsync(progress, cancellationToken);
        string summary = $"DNS ({preset}) applied to {ok}/{activeInterfaces.Count} active adapter(s).";
        progress?.Report(summary);
        return (ok > 0, summary);
    }

    public async Task<(bool Succeeded, string Summary)> FlushDnsCacheAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        progress?.Report("Running ipconfig /flushdns...");
        var res = await HiddenProcessRunner.RunAsync("ipconfig", "/flushdns", cancellationToken: cancellationToken);
        string output = string.IsNullOrWhiteSpace(res.StdOut) ? res.StdErr.Trim() : res.StdOut.Trim();
        progress?.Report(output);
        return (res.ExitCode == 0, output);
    }

    public Task<(bool Succeeded, string Summary)> RunDismRestoreHealthAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default) =>
        RunStreamingAdminCommandAsync("DISM.exe", "/Online /Cleanup-Image /RestoreHealth", progress, cancellationToken);

    public Task<(bool Succeeded, string Summary)> RunSfcScanNowAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default) =>
        RunStreamingAdminCommandAsync("sfc.exe", "/scannow", progress, cancellationToken, Encoding.Unicode);

    public async Task<(bool Succeeded, string Summary)> ResetNetworkStackAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!ElevationHelper.IsAdministrator())
        {
            return (false, "Administrator privileges required for network stack reset.");
        }

        (string File, string Args)[] steps =
        {
            ("netsh.exe", "winsock reset"),
            ("netsh.exe", "int ip reset"),
            ("ipconfig.exe", "/flushdns"),
            ("ipconfig.exe", "/release"),
            ("ipconfig.exe", "/renew")
        };

        int failed = 0;
        foreach (var (file, args) in steps)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report($"> {file} {args}");
            var res = await HiddenProcessRunner.RunAsync(file, args, timeoutMs: 25000, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(res.StdOut))
            {
                foreach (var line in res.StdOut.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    progress?.Report(line.Trim());
                }
            }
            if (res.ExitCode != 0 && file != "ipconfig.exe")
            {
                failed++;
            }
        }

        string msg = failed == 0
            ? "Network stack reset completed (Winsock + TCP/IP + DNS + DHCP). Reboot recommended."
            : $"Network stack reset finished with {failed} warning(s). Reboot recommended.";
        progress?.Report(msg);
        return (failed == 0, msg);
    }

    private static async Task<(bool Succeeded, string Summary)> RunStreamingAdminCommandAsync(
        string fileName,
        string arguments,
        IProgress<string>? progress,
        CancellationToken cancellationToken,
        Encoding? outputEncoding = null)
    {
        if (!ElevationHelper.IsAdministrator())
        {
            return (false, "Administrator privileges required.");
        }

        progress?.Report($"> {fileName} {arguments}");

        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        if (outputEncoding is not null)
        {
            psi.StandardOutputEncoding = outputEncoding;
            psi.StandardErrorEncoding = outputEncoding;
        }

        using var proc = new Process { StartInfo = psi };
        proc.OutputDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
            {
                progress?.Report(e.Data.Replace("\0", "").Trim());
            }
        };
        proc.ErrorDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
            {
                progress?.Report("[ERR] " + e.Data.Replace("\0", "").Trim());
            }
        };

        proc.Start();
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();

        using var cancelReg = cancellationToken.Register(() =>
        {
            try { if (!proc.HasExited) proc.Kill(); } catch { }
        });

        try
        {
            await proc.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            progress?.Report($"[Cancelled] {fileName} was stopped by user.");
            return (false, $"{fileName} cancelled by user.");
        }

        string done = $"{fileName} finished with ExitCode={proc.ExitCode}.";
        progress?.Report(done);
        return (proc.ExitCode == 0, done);
    }

    private static void TryStopService(string name)
    {
        try
        {
            using var sc = new ServiceController(name);
            if (sc.Status is ServiceControllerStatus.Running or ServiceControllerStatus.StartPending)
            {
                sc.Stop();
                sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15));
            }
        }
        catch { }
    }

    private static void TryStartService(string name)
    {
        try
        {
            using var sc = new ServiceController(name);
            if (sc.Status is ServiceControllerStatus.Stopped or ServiceControllerStatus.StopPending)
            {
                sc.Start();
                sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(15));
            }
        }
        catch { }
    }
}
