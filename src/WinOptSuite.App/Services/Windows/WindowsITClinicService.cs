using System.Diagnostics;
using System.IO.Compression;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;
using WinOptSuite.Core.Services;

namespace WinOptSuite.App.Services.Windows;

[SupportedOSPlatform("windows")]
public sealed class WindowsITClinicService : IITClinicService
{
    private static readonly Guid FolderIdDesktop = new("B4BFCC3A-DB2C-424C-B029-7FE99A87C641");
    private static readonly Guid FolderIdDocuments = new("FDD39AD0-238F-46AF-ADB4-6C85480369C7");
    private static readonly Guid FolderIdPictures = new("33E28130-4E1E-4676-835A-98395C3BC3BB");

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHSetKnownFolderPath(ref Guid rfid, uint dwFlags, IntPtr hToken, string pszPath);

    public async Task<HealthReportData> CollectHealthReportAsync(
        HardwareProfile hardware,
        LiveSystemSnapshot live,
        int startupEnabledCount,
        string appVersion,
        CancellationToken cancellationToken = default)
    {
        var minidumps = new List<string>();
        try
        {
            string dumpDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Minidump");
            if (Directory.Exists(dumpDir))
            {
                var files = new DirectoryInfo(dumpDir)
                    .GetFiles("*.dmp")
                    .OrderByDescending(f => f.LastWriteTime)
                    .Take(5);
                foreach (var f in files)
                {
                    minidumps.Add($"{f.Name} ({f.LastWriteTime:yyyy-MM-dd HH:mm})");
                }
            }
        }
        catch
        {
            // Ignore access errors when unprivileged.
        }

        var events = await QueryRecentSystemCriticalEventsAsync(cancellationToken);

        return new HealthReportData
        {
            GeneratedAtLocal = DateTime.Now,
            AppVersion = appVersion,
            MachineName = Environment.MachineName,
            Hardware = hardware,
            Live = live,
            StartupEnabledCount = startupEnabledCount,
            RecentMinidumps = minidumps,
            RecentCriticalEvents = events
        };
    }

    public Task<(bool Succeeded, string Summary)> ExportRemoteDiagnosticBundleAsync(
        HealthReportData report,
        IReadOnlyList<CrashDiagnosticEntry> crashes,
        string destinationZipPath,
        CancellationToken cancellationToken = default) =>
        Task.Run<(bool Succeeded, string Summary)>(() =>
        {
            try
            {
                string? dir = Path.GetDirectoryName(destinationZipPath);
                if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
                if (File.Exists(destinationZipPath)) File.Delete(destinationZipPath);

                using var fs = new FileStream(destinationZipPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
                using var archive = new ZipArchive(fs, ZipArchiveMode.Create, leaveOpen: false, entryNameEncoding: Encoding.UTF8);

                // 1. HTML Health Report
                WriteZipTextEntry(archive, "HealthReport.html", HealthReportBuilder.BuildHtml(report));

                // 2. Crash & BSOD 30-day diagnostics
                var sb = new StringBuilder();
                sb.AppendLine($"WinOptSuite Remote Diagnostic Bundle — {report.MachineName} ({report.AppVersion})");
                sb.AppendLine($"Generated: {report.GeneratedAtLocal:yyyy-MM-dd HH:mm:ss}");
                sb.AppendLine(new string('=', 72));
                if (crashes.Count == 0)
                {
                    sb.AppendLine("No BSOD / Kernel-Power 41 / WHEA crash records detected in the last 30 days.");
                }
                else
                {
                    foreach (var c in crashes)
                    {
                        sb.AppendLine($"[{c.TimeLocal:yyyy-MM-dd HH:mm}] {c.Category} | {c.Code}");
                        sb.AppendLine($"  Diagnosis: {c.PlainDiagnosis}");
                        if (!string.IsNullOrWhiteSpace(c.Details)) sb.AppendLine($"  Details: {c.Details}");
                        sb.AppendLine();
                    }
                }
                WriteZipTextEntry(archive, "CrashDiagnostics_30d.txt", sb.ToString());

                // 3. Machine-readable summary JSON
                string summaryJson = JsonSerializer.Serialize(new
                {
                    report.MachineName,
                    report.AppVersion,
                    report.GeneratedAtLocal,
                    report.StartupEnabledCount,
                    Os = report.Hardware.Os,
                    Cpu = report.Hardware.Cpu,
                    Ram = report.Hardware.Ram,
                    Power = report.Hardware.Power,
                    Gpus = report.Hardware.Gpus,
                    Disks = report.Hardware.Disks,
                    CriticalEventsCount = report.RecentCriticalEvents.Count,
                    CrashRecordsCount = crashes.Count
                }, new JsonSerializerOptions { WriteIndented = true });
                WriteZipTextEntry(archive, "SystemSummary.json", summaryJson);

                // 4. Optional app crash.log if present
                string appCrashLog = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "WinOptSuite",
                    "logs",
                    "crash.log");
                if (File.Exists(appCrashLog))
                {
                    WriteZipTextEntry(archive, "WinOptSuite_crash.log", File.ReadAllText(appCrashLog));
                }

                return (true, $"Diagnostic bundle exported: {destinationZipPath}");
            }
            catch (Exception ex)
            {
                return (false, $"Failed to export diagnostic bundle: {ex.Message}");
            }
        }, cancellationToken);

    private static void WriteZipTextEntry(ZipArchive archive, string entryName, string content)
    {
        var entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        writer.Write(content);
    }

    public async Task<bool> IsWingetAvailableAsync(CancellationToken cancellationToken = default)
    {
        var (code, _) = await RunHiddenCaptureAsync("winget.exe", "--version", cancellationToken);
        return code == 0;
    }

    public async Task<(bool Succeeded, string Summary)> InstallWingetAppsAsync(
        IEnumerable<string> wingetIds,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var list = wingetIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (list.Count == 0) return (false, "No packages selected.");

        if (!await IsWingetAvailableAsync(cancellationToken))
        {
            return (false, "winget is not installed on this Windows system.");
        }

        int ok = 0, fail = 0;
        foreach (var id in list)
        {
            progress?.Report($"[winget] Installing {id}...");
            string args = $"install --id \"{id}\" --exact --silent --accept-package-agreements --accept-source-agreements";
            int code = await RunHiddenStreamingAsync("winget.exe", args, progress, cancellationToken);
            if (code == 0 || code == unchecked((int)0x8A15002B)) // already installed
            {
                ok++;
                progress?.Report($"[winget] ✓ {id}");
            }
            else
            {
                fail++;
                progress?.Report($"[winget] ✗ {id} (exit {code})");
            }
        }

        return (fail == 0, $"winget install completed: {ok} succeeded, {fail} failed.");
    }

    public async Task<(bool Succeeded, string Summary)> UpgradeAllWingetAppsAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!await IsWingetAvailableAsync(cancellationToken))
        {
            return (false, "winget is not installed on this Windows system.");
        }

        progress?.Report("[winget] Checking & upgrading installed packages...");
        string args = "upgrade --all --silent --accept-package-agreements --accept-source-agreements";
        int code = await RunHiddenStreamingAsync("winget.exe", args, progress, cancellationToken);
        return (code == 0, code == 0 ? "winget upgrade --all completed." : $"winget upgrade exited with code {code}.");
    }

    public async Task<(bool Succeeded, string Summary)> BackupDriversAsync(
        string destinationFolder,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(destinationFolder))
        {
            return (false, "Destination folder is required.");
        }

        try
        {
            Directory.CreateDirectory(destinationFolder);
        }
        catch (Exception ex)
        {
            return (false, $"Cannot create folder: {ex.Message}");
        }

        progress?.Report($"[Driver Backup] Exporting 3rd-party drivers to {destinationFolder}...");
        string args = $"/online /export-driver /destination:\"{destinationFolder}\"";
        int code = await RunHiddenStreamingAsync("dism.exe", args, progress, cancellationToken);
        return (code == 0, code == 0
            ? $"Drivers backed up to: {destinationFolder}"
            : $"DISM export-driver failed (exit {code}). Make sure you are running as Administrator.");
    }

    public async Task<(bool Succeeded, string Summary)> RestoreDriversAsync(
        string sourceFolder,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourceFolder) || !Directory.Exists(sourceFolder))
        {
            return (false, "Source driver backup folder does not exist.");
        }

        string infPattern = Path.Combine(sourceFolder, "*.inf");
        progress?.Report($"[Driver Restore] Installing drivers from {sourceFolder}...");
        string args = $"/add-driver \"{infPattern}\" /subdirs /install";
        int code = await RunHiddenStreamingAsync("pnputil.exe", args, progress, cancellationToken);
        // pnputil returns 0 (success) or 3010 (success, reboot required) or 259 (no more items / already up to date)
        bool ok = code == 0 || code == 3010 || code == 259;
        return (ok, ok
            ? (code == 3010 ? "Drivers restored (reboot recommended)." : "Drivers restored successfully.")
            : $"pnputil restore exited with code {code}. Make sure you are running as Administrator.");
    }

    public async Task<IReadOnlyList<DriverPackageInfo>> ScanOldDriverPackagesAsync(CancellationToken cancellationToken = default)
    {
        var (code, output) = await RunHiddenCaptureAsync("pnputil.exe", "/enum-drivers", cancellationToken);
        if (code != 0)
        {
            return Array.Empty<DriverPackageInfo>();
        }

        return DriverStoreParser.ParsePnpUtilOutput(output);
    }

    public async Task<(bool Succeeded, string Summary)> DeleteOldDriverPackagesAsync(
        IEnumerable<string> publishedInfNames,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var targets = publishedInfNames
            .Where(n => !string.IsNullOrWhiteSpace(n) && n.StartsWith("oem", StringComparison.OrdinalIgnoreCase) && n.EndsWith(".inf", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (targets.Count == 0) return (false, "No valid oem*.inf packages selected.");

        int ok = 0, skipped = 0;
        foreach (var inf in targets)
        {
            // Intentionally NO /force flag so Windows refuses if the driver is currently in use!
            progress?.Report($"[DriverStore] Removing unused old package {inf}...");
            var (code, output) = await RunHiddenCaptureAsync("pnputil.exe", $"/delete-driver {inf}", cancellationToken);
            if (code == 0)
            {
                ok++;
                progress?.Report($"[DriverStore] ✓ Deleted {inf}");
            }
            else
            {
                skipped++;
                progress?.Report($"[DriverStore] ↷ Skipped {inf} (in use or protected)");
            }
        }

        return (ok > 0 || skipped == 0, $"DriverStore cleanup: {ok} deleted, {skipped} skipped (in use).");
    }

    public Task<IReadOnlyList<LargeFolderEntry>> ScanTopLargeFoldersAsync(
        string rootPath,
        int maxResults = 20,
        CancellationToken cancellationToken = default)
    {
        return Task.Run<IReadOnlyList<LargeFolderEntry>>(() =>
        {
            var results = new List<LargeFolderEntry>();
            if (!Directory.Exists(rootPath)) return results;

            string[] topDirs;
            try
            {
                topDirs = Directory.GetDirectories(rootPath);
            }
            catch
            {
                return results;
            }

            foreach (var dir in topDirs)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var attr = File.GetAttributes(dir);
                    if ((attr & FileAttributes.ReparsePoint) != 0) continue;

                    long size = CalculateDirectorySizeSafe(dir, maxDepth: 4, cancellationToken);
                    if (size > 0)
                    {
                        results.Add(new LargeFolderEntry(dir, size));
                    }
                }
                catch
                {
                    // Skip unreadable system directories.
                }
            }

            return results
                .OrderByDescending(r => r.SizeBytes)
                .Take(maxResults)
                .ToList();
        }, cancellationToken);
    }

    public async Task<(bool Succeeded, string Summary)> RunWinSxSCleanupAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        progress?.Report("[WinSxS] Running DISM /Online /Cleanup-Image /StartComponentCleanup...");
        int code = await RunHiddenStreamingAsync(
            "dism.exe",
            "/Online /Cleanup-Image /StartComponentCleanup",
            progress,
            cancellationToken);
        return (code == 0, code == 0
            ? "WinSxS component cleanup completed."
            : $"DISM cleanup exited with code {code}.");
    }

    public Task<(bool Succeeded, string Summary)> CleanBrowserCachesAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var cacheDirs = new[]
            {
                Path.Combine(localAppData, "Google", "Chrome", "User Data", "Default", "Cache", "Cache_Data"),
                Path.Combine(localAppData, "Google", "Chrome", "User Data", "Default", "Code Cache"),
                Path.Combine(localAppData, "Microsoft", "Edge", "User Data", "Default", "Cache", "Cache_Data"),
                Path.Combine(localAppData, "Microsoft", "Edge", "User Data", "Default", "Code Cache")
            };

            int filesDeleted = 0;
            long bytesFreed = 0;

            foreach (var dir in cacheDirs)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!Directory.Exists(dir)) continue;

                progress?.Report($"[Cache] Cleaning {dir}...");
                try
                {
                    foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                    {
                        try
                        {
                            long len = new FileInfo(file).Length;
                            File.Delete(file);
                            filesDeleted++;
                            bytesFreed += len;
                        }
                        catch
                        {
                            // Skip locked files if browser is open.
                        }
                    }
                }
                catch
                {
                    // Ignore inaccessible subdirectories.
                }
            }

            double freedMb = bytesFreed / (1024.0 * 1024.0);
            return (true, $"Browser cache cleaned: {filesDeleted} files (~{freedMb:F1} MB freed). Passwords/bookmarks untouched.");
        }, cancellationToken);
    }

    public Task<(bool Succeeded, string Summary)> CleanGpuShaderCacheAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var shaderDirs = new[]
            {
                Path.Combine(localAppData, "NVIDIA", "DXCache"),
                Path.Combine(localAppData, "NVIDIA", "GLCache"),
                Path.Combine(localAppData, "AMD", "DxCache"),
                Path.Combine(localAppData, "Intel", "ShaderCache"),
                Path.Combine(localAppData, "D3DSCache")
            };

            int filesDeleted = 0;
            long bytesFreed = 0;

            foreach (var dir in shaderDirs)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!Directory.Exists(dir)) continue;

                progress?.Report($"[GPU Shader Cache] Cleaning {dir}...");
                try
                {
                    foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                    {
                        try
                        {
                            long len = new FileInfo(file).Length;
                            File.Delete(file);
                            filesDeleted++;
                            bytesFreed += len;
                        }
                        catch
                        {
                            // Skip in-use shader files safely.
                        }
                    }
                }
                catch
                {
                    // Ignore inaccessible subdirectories.
                }
            }

            double freedMb = bytesFreed / (1024.0 * 1024.0);
            return (true, $"GPU shader cache cleaned: {filesDeleted} files (~{freedMb:F1} MB freed).");
        }, cancellationToken);
    }

    public Task<IReadOnlyList<UserFolderInfo>> GetUserFoldersInfoAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run<IReadOnlyList<UserFolderInfo>>(() =>
        {
            string sysRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";
            var kinds = new[] { UserFolderKind.Desktop, UserFolderKind.Documents, UserFolderKind.Pictures };
            var list = new List<UserFolderInfo>();

            foreach (var kind in kinds)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string path = GetSpecialFolderPath(kind);
                long size = Directory.Exists(path) ? CalculateDirectorySizeSafe(path, maxDepth: 5, cancellationToken) : 0;
                bool nonSystem = !string.IsNullOrEmpty(path) &&
                                 !path.StartsWith(sysRoot, StringComparison.OrdinalIgnoreCase);
                list.Add(new UserFolderInfo
                {
                    Kind = kind,
                    CurrentPath = path,
                    SizeBytes = size,
                    IsOnNonSystemDrive = nonSystem
                });
            }

            return list;
        }, cancellationToken);
    }

    public async Task<(bool Succeeded, string Summary)> BackupUserFoldersAsync(
        IEnumerable<UserFolderKind> folders,
        string destinationRoot,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(destinationRoot))
        {
            return (false, "Destination folder is required.");
        }

        var selected = folders.Distinct().ToList();
        if (selected.Count == 0) return (false, "No user folders selected.");

        Directory.CreateDirectory(destinationRoot);
        int ok = 0, fail = 0;

        foreach (var kind in selected)
        {
            string src = GetSpecialFolderPath(kind);
            if (string.IsNullOrWhiteSpace(src) || !Directory.Exists(src)) continue;

            string dest = Path.Combine(destinationRoot, kind.ToString());
            if (IsSameOrSubPath(src, dest))
            {
                progress?.Report($"[Backup] ✗ Skipped {kind}: destination is inside source folder.");
                fail++;
                continue;
            }

            Directory.CreateDirectory(dest);
            progress?.Report($"[Backup] Copying {kind} ({src} -> {dest})...");
            int code = await RunRobocopyAsync(src, dest, progress, cancellationToken);
            if (code >= 0 && code < 8)
            {
                ok++;
                progress?.Report($"[Backup] ✓ {kind} backed up.");
            }
            else
            {
                fail++;
                progress?.Report($"[Backup] ✗ {kind} robocopy error (code {code}).");
            }
        }

        return (fail == 0 && ok > 0, $"User folder backup finished: {ok} succeeded, {fail} failed.");
    }

    public async Task<(bool Succeeded, string Summary)> RelocateUserFolderAsync(
        UserFolderKind folder,
        string newTargetPath,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(newTargetPath))
        {
            return (false, "Target path is required.");
        }

        string fullTarget = Path.GetFullPath(newTargetPath.Trim());
        string? root = Path.GetPathRoot(fullTarget);
        if (string.Equals(fullTarget.TrimEnd('\\'), root?.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
        {
            return (false, "Target path cannot be a bare drive root (use a subfolder like D:\\Users\\Name\\Desktop).");
        }

        string currentSrc = GetSpecialFolderPath(folder);
        if (string.Equals(Path.GetFullPath(currentSrc).TrimEnd('\\'), fullTarget.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
        {
            return (false, $"{folder} is already located at {fullTarget}.");
        }

        if (IsSameOrSubPath(currentSrc, fullTarget))
        {
            return (false, "Target path cannot be inside the current folder.");
        }

        Directory.CreateDirectory(fullTarget);
        progress?.Report($"[Relocate] Copying {folder} files to {fullTarget} (original files preserved until verified)...");
        int copyCode = await RunRobocopyAsync(currentSrc, fullTarget, progress, cancellationToken);
        if (copyCode < 0 || copyCode >= 8)
        {
            return (false, $"File copy failed (robocopy exit {copyCode}). Folder location was NOT changed.");
        }

        // Update Known Folder via Shell API + Registry User Shell Folders.
        Guid folderId = folder switch
        {
            UserFolderKind.Desktop => FolderIdDesktop,
            UserFolderKind.Documents => FolderIdDocuments,
            _ => FolderIdPictures
        };

        int hr = SHSetKnownFolderPath(ref folderId, 0, IntPtr.Zero, fullTarget);
        if (hr != 0)
        {
            // Fallback: update User Shell Folders registry directly.
            string regName = folder switch
            {
                UserFolderKind.Desktop => "Desktop",
                UserFolderKind.Documents => "Personal",
                _ => "My Pictures"
            };
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders", writable: true);
            key?.SetValue(regName, fullTarget, RegistryValueKind.ExpandString);
        }

        progress?.Report($"[Relocate] ✓ {folder} now points to {fullTarget}. (Original files in {currentSrc} were kept safely as backup.)");
        return (true, $"{folder} relocated to {fullTarget}. Re-login or restart Explorer if icons don't refresh immediately.");
    }

    public async Task<PingTestResult> RunPingTestAsync(
        string host,
        int count = 4,
        CancellationToken cancellationToken = default)
    {
        string target = string.IsNullOrWhiteSpace(host) ? "1.1.1.1" : host.Trim();
        int sent = WinOptSuite.Core.CompatMath.Clamp(count, 1, 10);
        int received = 0;
        long min = long.MaxValue, max = 0, sum = 0;

        try
        {
            using var ping = new Ping();
            for (int i = 0; i < sent; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var reply = await ping.SendPingAsync(target, 2000);
                if (reply.Status == IPStatus.Success)
                {
                    received++;
                    long ms = reply.RoundtripTime;
                    if (ms < min) min = ms;
                    if (ms > max) max = ms;
                    sum += ms;
                }
            }

            if (received == 0)
            {
                return new PingTestResult(target, sent, 0, 0, 0, 0, "Request timed out (100% loss).");
            }

            return new PingTestResult(target, sent, received, min, sum / received, max);
        }
        catch (Exception ex)
        {
            return new PingTestResult(target, sent, 0, 0, 0, 0, ex.Message);
        }
    }

    public async Task<IReadOnlyList<WifiProfileInfo>> GetSavedWifiProfilesAsync(CancellationToken cancellationToken = default)
    {
        var results = new List<WifiProfileInfo>();
        var (code, listOut) = await RunHiddenCaptureAsync("netsh.exe", "wlan show profiles", cancellationToken);
        if (code != 0 || string.IsNullOrWhiteSpace(listOut))
        {
            return results;
        }

        var profileNames = new List<string>();
        foreach (var rawLine in listOut.Split('\n'))
        {
            int idx = rawLine.IndexOf(':');
            if (idx <= 0) continue;
            string left = rawLine[..idx];
            if (left.Contains("Profile", StringComparison.OrdinalIgnoreCase) ||
                left.Contains("設定檔", StringComparison.Ordinal) ||
                left.Contains("プロファイル", StringComparison.Ordinal))
            {
                string name = rawLine[(idx + 1)..].Trim();
                if (!string.IsNullOrEmpty(name) && !profileNames.Contains(name, StringComparer.Ordinal))
                {
                    profileNames.Add(name);
                }
            }
        }

        foreach (var ssid in profileNames)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (pCode, detail) = await RunHiddenCaptureAsync("netsh.exe", $"wlan show profile name=\"{ssid.Replace("\"", "")}\" key=clear", cancellationToken);
            if (pCode != 0) continue;

            string sec = "—";
            string pwd = "(Open / Protected)";
            foreach (var rawLine in detail.Split('\n'))
            {
                int idx = rawLine.IndexOf(':');
                if (idx <= 0) continue;
                string k = rawLine[..idx].Trim();
                string v = rawLine[(idx + 1)..].Trim();
                if (k.Contains("Authentication", StringComparison.OrdinalIgnoreCase) ||
                    k.Contains("驗證", StringComparison.Ordinal) ||
                    k.Contains("認証", StringComparison.Ordinal))
                {
                    sec = v;
                }
                else if (k.Contains("Key Content", StringComparison.OrdinalIgnoreCase) ||
                         k.Contains("金鑰內容", StringComparison.Ordinal) ||
                         k.Contains("主要なコンテンツ", StringComparison.Ordinal))
                {
                    pwd = v;
                }
            }

            results.Add(new WifiProfileInfo(ssid, sec, pwd));
        }

        return results;
    }

    public async Task<IReadOnlyList<PingNodeBenchmark>> RunMultiNodePingBenchmarkAsync(CancellationToken cancellationToken = default)
    {
        var nodes = new (string Label, string Host)[]
        {
            ("中華電信 HiNet DNS", "168.95.1.1"),
            ("Cloudflare DNS", "1.1.1.1"),
            ("Google DNS", "8.8.8.8"),
            ("Quad9 DNS", "9.9.9.9"),
            ("OpenDNS", "208.67.222.222")
        };

        var tasks = nodes.Select(async n =>
        {
            var res = await RunPingTestAsync(n.Host, count: 4, cancellationToken);
            return new PingNodeBenchmark(n.Label, n.Host, res);
        });

        var list = await Task.WhenAll(tasks);
        return list
            .OrderBy(x => x.Result.Received == 0 ? long.MaxValue : x.Result.AvgMs)
            .ToList();
    }

    public async Task<(bool Succeeded, string Summary)> ExportWifiProfilesAsync(
        string destinationFolder,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(destinationFolder))
        {
            return (false, "Destination folder is empty.");
        }

        try
        {
            Directory.CreateDirectory(destinationFolder);
            progress?.Report($"[Wi-Fi] Exporting saved Wi-Fi profiles (with keys) to {destinationFolder}...");
            var (code, output) = await RunHiddenCaptureAsync(
                "netsh.exe",
                $"wlan export profile folder=\"{destinationFolder}\" key=clear",
                cancellationToken);

            int xmlCount = Directory.GetFiles(destinationFolder, "*.xml").Length;
            if (code == 0 || xmlCount > 0)
            {
                progress?.Report($"[Wi-Fi] Exported {xmlCount} profile(s).");
                return (true, $"Exported {xmlCount} Wi-Fi profile(s) to {destinationFolder}.");
            }

            return (false, string.IsNullOrWhiteSpace(output) ? "No Wi-Fi profiles exported." : output.Trim());
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public async Task<(bool Succeeded, string Summary)> ImportWifiProfilesAsync(
        string sourceFolder,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourceFolder) || !Directory.Exists(sourceFolder))
        {
            return (false, "Source folder does not exist.");
        }

        try
        {
            var xmlFiles = Directory.GetFiles(sourceFolder, "*.xml", SearchOption.TopDirectoryOnly);
            if (xmlFiles.Length == 0)
            {
                return (false, "No Wi-Fi XML profile files found in selected folder.");
            }

            int ok = 0;
            foreach (var file in xmlFiles)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var (code, _) = await RunHiddenCaptureAsync(
                    "netsh.exe",
                    $"wlan add profile filename=\"{file}\" user=all",
                    cancellationToken);
                if (code == 0)
                {
                    ok++;
                    progress?.Report($"[Wi-Fi] Imported {Path.GetFileName(file)}");
                }
            }

            return (ok > 0, $"Imported {ok}/{xmlFiles.Length} Wi-Fi profile(s).");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public Task<IReadOnlyList<CrashDiagnosticEntry>> AnalyzeRecentCrashesAsync(
        int days = 30,
        CancellationToken cancellationToken = default) =>
        Task.Run<IReadOnlyList<CrashDiagnosticEntry>>(() =>
        {
            var list = new List<CrashDiagnosticEntry>();
            var cutoff = DateTime.Now.AddDays(-Math.Max(1, days));

            // 1. Scan Minidump files
            try
            {
                string dumpDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Minidump");
                if (Directory.Exists(dumpDir))
                {
                    foreach (var fi in new DirectoryInfo(dumpDir).GetFiles("*.dmp").OrderByDescending(f => f.LastWriteTime).Take(10))
                    {
                        if (fi.LastWriteTime < cutoff) continue;
                        list.Add(new CrashDiagnosticEntry(
                            fi.LastWriteTime,
                            "Minidump",
                            "BSOD .dmp",
                            "偵測到藍屏傾印檔（Minidump）：系統近期曾發生藍屏重啟，請對照下方 BugCheck 代碼或更新顯卡／晶片組驅動。",
                            $"{fi.Name} ({fi.Length / 1024.0:F0} KB)"));
                    }
                }
            }
            catch { }

            // 2. Scan Windows System EventLog (Kernel-Power 41, BugCheck 1001, WHEA-Logger 18/19)
            try
            {
                using var log = new EventLog("System");
                int scanned = 0;
                for (int i = log.Entries.Count - 1; i >= 0 && scanned < 2500 && list.Count < 35; i--)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    scanned++;
                    var entry = log.Entries[i];
                    if (entry.TimeGenerated < cutoff) break;

                    int eid = (int)(entry.InstanceId & 0xFFFF);
                    string src = entry.Source ?? "";
                    bool isTarget =
                        (eid == 41 && src.IndexOf("Kernel-Power", StringComparison.OrdinalIgnoreCase) >= 0) ||
                        (eid == 1001 && (src.IndexOf("BugCheck", StringComparison.OrdinalIgnoreCase) >= 0 || src.IndexOf("WER", StringComparison.OrdinalIgnoreCase) >= 0)) ||
                        ((eid == 18 || eid == 19) && src.IndexOf("WHEA", StringComparison.OrdinalIgnoreCase) >= 0);

                    if (!isTarget) continue;

                    string msg = (entry.Message ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
                    string code = eid == 41 ? "Event 41"
                        : src.IndexOf("WHEA", StringComparison.OrdinalIgnoreCase) >= 0 ? $"WHEA {eid}"
                        : CrashDiagnosticsAdvisor.ExtractBugCheckCode(msg);

                    string diagnosis = CrashDiagnosticsAdvisor.DiagnoseEvent(src, eid, msg);
                    string snippet = msg.Length > 180 ? msg.Substring(0, 180) + "..." : msg;
                    list.Add(new CrashDiagnosticEntry(entry.TimeGenerated, src, code, diagnosis, snippet));
                }
            }
            catch { }

            return list.OrderByDescending(x => x.TimeLocal).ToList();
        }, cancellationToken);

    public async Task<(bool Succeeded, string Summary, string? ReportHtmlPath)> RunSleepStudyReportAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            progress?.Report("[SleepStudy] Checking supported sleep states (powercfg /a)...");
            var (_, availOut) = await RunHiddenCaptureAsync("powercfg.exe", "/a", cancellationToken);
            if (!string.IsNullOrWhiteSpace(availOut))
            {
                bool hasS0 = availOut.IndexOf("S0 Low Power Idle", StringComparison.OrdinalIgnoreCase) >= 0;
                progress?.Report(hasS0
                    ? "[SleepStudy] Detected Modern Standby (S0 Low Power Idle) — if laptop overheats/drains in sleep, enable Force-Hibernate tweak."
                    : "[SleepStudy] Standard S3 / Hibernation sleep states reported.");
            }

            progress?.Report("[SleepStudy] Checking active wake blockers (powercfg /requests)...");
            var (_, reqOut) = await RunHiddenCaptureAsync("powercfg.exe", "/requests", cancellationToken);
            if (!string.IsNullOrWhiteSpace(reqOut))
            {
                foreach (var line in reqOut.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Take(8))
                {
                    progress?.Report("  " + line.Trim());
                }
            }

            string outPath = Path.Combine(Path.GetTempPath(), $"WinOptSuite_SleepStudy_{DateTime.Now:yyyyMMdd_HHmm}.html");
            progress?.Report($"[SleepStudy] Generating Microsoft SleepStudy HTML report -> {outPath}...");
            var (code, ssOut) = await RunHiddenCaptureAsync("powercfg.exe", $"/sleepstudy /output \"{outPath}\"", cancellationToken);

            if (code == 0 && File.Exists(outPath))
            {
                return (true, $"SleepStudy report generated: {outPath}", outPath);
            }

            // Fallback to /energy or /systemsleepdiagnostics info if S0 SleepStudy isn't supported on older S3 hardware
            return (false, string.IsNullOrWhiteSpace(ssOut)
                ? "SleepStudy requires Administrator privileges and Modern Standby (S0) hardware."
                : ssOut.Trim(), null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message, null);
        }
    }

    public Task<IReadOnlyList<FileLockProcessInfo>> FindLockingProcessesAsync(
        string filePath,
        CancellationToken cancellationToken = default) =>
        Task.Run<IReadOnlyList<FileLockProcessInfo>>(() =>
        {
            var results = new List<FileLockProcessInfo>();
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return results;
            }

            uint sessionHandle = 0;
            string sessionKey = Guid.NewGuid().ToString("N");
            int res = RmStartSession(out sessionHandle, 0, sessionKey);
            if (res != 0)
            {
                return results;
            }

            try
            {
                string[] resources = { filePath };
                res = RmRegisterResources(sessionHandle, (uint)resources.Length, resources, 0, null, 0, null);
                if (res != 0)
                {
                    return results;
                }

                uint pnProcInfoNeeded = 0;
                uint pnProcInfo = 0;
                uint lpdwRebootReasons = 0;

                res = RmGetList(sessionHandle, out pnProcInfoNeeded, ref pnProcInfo, null, ref lpdwRebootReasons);
                if (res == ErrorMoreData && pnProcInfoNeeded > 0)
                {
                    var processInfo = new RM_PROCESS_INFO[pnProcInfoNeeded];
                    pnProcInfo = pnProcInfoNeeded;
                    res = RmGetList(sessionHandle, out pnProcInfoNeeded, ref pnProcInfo, processInfo, ref lpdwRebootReasons);
                    if (res == 0)
                    {
                        for (int i = 0; i < pnProcInfo; i++)
                        {
                            int pid = processInfo[i].Process.dwProcessId;
                            string name = processInfo[i].strAppName ?? "";
                            try
                            {
                                using var p = Process.GetProcessById(pid);
                                if (!string.IsNullOrWhiteSpace(p.ProcessName))
                                {
                                    name = p.ProcessName;
                                }
                            }
                            catch { }

                            bool isProtected = CrashDiagnosticsAdvisor.IsProtectedSystemProcess(name);
                            results.Add(new FileLockProcessInfo(pid, name, processInfo[i].strAppName ?? name, isProtected));
                        }
                    }
                }
            }
            finally
            {
                RmEndSession(sessionHandle);
            }

            return results;
        }, cancellationToken);

    public Task<(bool Succeeded, string Summary)> TerminateLockingProcessAsync(
        int processId,
        CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            try
            {
                using var proc = Process.GetProcessById(processId);
                if (CrashDiagnosticsAdvisor.IsProtectedSystemProcess(proc.ProcessName))
                {
                    return (false, $"Refused to terminate protected system process: {proc.ProcessName} (PID {processId}).");
                }

                string pName = proc.ProcessName;
                proc.Kill();
                proc.WaitForExit(3000);
                return (true, $"Terminated locking process: {pName} (PID {processId}).");
            }
            catch (Exception ex)
            {
                return (false, $"Failed to terminate PID {processId}: {ex.Message}");
            }
        }, cancellationToken);

    private static string GetHostsFilePath() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "etc", "hosts");

    public Task<(bool Succeeded, string Content, string HostsPath)> ReadHostsFileAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            string path = GetHostsFilePath();
            try
            {
                string text = File.Exists(path) ? File.ReadAllText(path) : "";
                return (true, text, path);
            }
            catch (Exception ex)
            {
                return (false, ex.Message, path);
            }
        }, cancellationToken);

    public Task<(bool Succeeded, string Summary)> SaveHostsFileAsync(string content, CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            string path = GetHostsFilePath();
            string backupPath = path + ".winoptsuite.bak";
            try
            {
                if (File.Exists(path) && !File.Exists(backupPath))
                {
                    File.Copy(path, backupPath, overwrite: false);
                }

                File.WriteAllText(path, content ?? "");
                return (true, $"Saved hosts file ({path}). Backup kept at {backupPath}.");
            }
            catch (Exception ex)
            {
                return (false, $"Failed to save hosts file (Admin required): {ex.Message}");
            }
        }, cancellationToken);

    public Task<(bool Succeeded, string Summary)> RestoreHostsBackupAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            string path = GetHostsFilePath();
            string backupPath = path + ".winoptsuite.bak";
            try
            {
                if (!File.Exists(backupPath))
                {
                    return (false, "No WinOptSuite hosts backup found.");
                }

                File.Copy(backupPath, path, overwrite: true);
                return (true, $"Restored hosts file from {backupPath}.");
            }
            catch (Exception ex)
            {
                return (false, $"Failed to restore hosts backup: {ex.Message}");
            }
        }, cancellationToken);

    private const int ErrorMoreData = 234;
    private const int CchRmMaxAppName = 255;
    private const int CchRmMaxSvcName = 63;

    [StructLayout(LayoutKind.Sequential)]
    private struct RM_UNIQUE_PROCESS
    {
        public int dwProcessId;
        public System.Runtime.InteropServices.ComTypes.FILETIME ProcessStartTime;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct RM_PROCESS_INFO
    {
        public RM_UNIQUE_PROCESS Process;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CchRmMaxAppName + 1)]
        public string strAppName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CchRmMaxSvcName + 1)]
        public string strServiceShortName;
        public int ApplicationType;
        public uint AppStatus;
        public uint TSSessionId;
        [MarshalAs(UnmanagedType.Bool)]
        public bool bRestartable;
    }

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    private static extern int RmStartSession(out uint pSessionHandle, int dwSessionFlags, string strSessionKey);

    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
    private static extern int RmRegisterResources(
        uint pSessionHandle,
        uint nFiles,
        string[]? rgsFilenames,
        uint nApplications,
        RM_UNIQUE_PROCESS[]? rgApplications,
        uint nServices,
        string[]? rgsServiceNames);

    [DllImport("rstrtmgr.dll")]
    private static extern int RmGetList(
        uint dwSessionHandle,
        out uint pnProcInfoNeeded,
        ref uint pnProcInfo,
        [In, Out] RM_PROCESS_INFO[]? rgAffectedApps,
        ref uint lpdwRebootReasons);

    [DllImport("rstrtmgr.dll")]
    private static extern int RmEndSession(uint pSessionHandle);

    private static string GetSpecialFolderPath(UserFolderKind kind) => kind switch
    {
        UserFolderKind.Desktop => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        UserFolderKind.Documents => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        _ => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
    };

    private static bool IsSameOrSubPath(string parentPath, string candidateChild)
    {
        string p = Path.GetFullPath(parentPath).TrimEnd('\\') + "\\";
        string c = Path.GetFullPath(candidateChild).TrimEnd('\\') + "\\";
        return c.StartsWith(p, StringComparison.OrdinalIgnoreCase);
    }

    private static long CalculateDirectorySizeSafe(string dir, int maxDepth, CancellationToken ct)
    {
        if (maxDepth < 0) return 0;
        long total = 0;

        try
        {
            foreach (var file in Directory.EnumerateFiles(dir))
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    total += new FileInfo(file).Length;
                }
                catch
                {
                    // Ignore locked or deleted files.
                }
            }

            if (maxDepth == 0) return total;

            foreach (var sub in Directory.EnumerateDirectories(dir))
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    var attr = File.GetAttributes(sub);
                    if ((attr & FileAttributes.ReparsePoint) != 0) continue;
                    total += CalculateDirectorySizeSafe(sub, maxDepth - 1, ct);
                }
                catch
                {
                    // Skip inaccessible directories.
                }
            }
        }
        catch
        {
            // Ignore access denied.
        }

        return total;
    }

    private static async Task<List<SystemEventSummary>> QueryRecentSystemCriticalEventsAsync(CancellationToken ct)
    {
        // Last 7 days (604800000 ms), Level 1 (Critical) or 2 (Error), top 10 newest.
        // Use /f:xml so parsing is 100% independent of Windows UI language (zh-TW / ja-JP / en-US).
        const string args = "qe System \"/q:*[System[(Level=1 or Level=2) and TimeCreated[timediff(@SystemTime) <= 604800000]]]\" /c:10 /rd:true /f:xml";
        var (code, output) = await RunHiddenCaptureAsync("wevtutil.exe", args, ct);
        if (code != 0 || string.IsNullOrWhiteSpace(output))
        {
            return new List<SystemEventSummary>();
        }

        return WindowsCliOutputParser.ParseWevtutilXmlEvents(output);
    }

    private static Task<int> RunRobocopyAsync(string src, string dest, IProgress<string>? progress, CancellationToken ct)
    {
        string args = $"\"{src.TrimEnd('\\')}\" \"{dest.TrimEnd('\\')}\" /E /R:1 /W:1 /MT:4 /NP /NFL /NDL /NJH";
        return RunHiddenStreamingAsync("robocopy.exe", args, progress, ct);
    }

    private static async Task<(int ExitCode, string Output)> RunHiddenCaptureAsync(string fileName, string arguments, CancellationToken ct)
    {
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

        try
        {
            using var proc = Process.Start(psi);
            if (proc is null) return (-1, "");
            var stdoutTask = proc.StandardOutput.ReadToEndAsync(ct);
            var stderrTask = proc.StandardError.ReadToEndAsync(ct);
            await proc.WaitForExitAsync(ct);
            string stdout = await stdoutTask;
            string stderr = await stderrTask;
            return (proc.ExitCode, string.IsNullOrWhiteSpace(stdout) ? stderr : stdout);
        }
        catch
        {
            return (-1, "");
        }
    }

    private static async Task<int> RunHiddenStreamingAsync(string fileName, string arguments, IProgress<string>? progress, CancellationToken ct)
    {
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

        try
        {
            using var proc = Process.Start(psi);
            if (proc is null) return -1;

            using var cancelReg = ct.Register(() =>
            {
                try { if (!proc.HasExited) proc.Kill(); } catch { }
            });

            var t1 = Task.Run(async () =>
            {
                while (!proc.StandardOutput.EndOfStream)
                {
                    string? line = await proc.StandardOutput.ReadLineAsync(ct);
                    if (!string.IsNullOrWhiteSpace(line)) progress?.Report(line!.Trim());
                }
            }, ct);

            var t2 = Task.Run(async () =>
            {
                while (!proc.StandardError.EndOfStream)
                {
                    string? line = await proc.StandardError.ReadLineAsync(ct);
                    if (!string.IsNullOrWhiteSpace(line)) progress?.Report(line!.Trim());
                }
            }, ct);

            await Task.WhenAll(t1, t2, proc.WaitForExitAsync(ct));
            return proc.ExitCode;
        }
        catch (OperationCanceledException)
        {
            progress?.Report($"[Cancelled] {fileName} stopped by user.");
            return -2;
        }
        catch
        {
            return -1;
        }
    }
}
