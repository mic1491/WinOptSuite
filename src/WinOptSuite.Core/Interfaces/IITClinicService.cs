using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Interfaces;

public interface IITClinicService
{
    // Health report & Remote Diagnostic ZIP bundle
    Task<HealthReportData> CollectHealthReportAsync(
        HardwareProfile hardware,
        LiveSystemSnapshot live,
        int startupEnabledCount,
        string appVersion,
        CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> ExportRemoteDiagnosticBundleAsync(
        HealthReportData report,
        IReadOnlyList<CrashDiagnosticEntry> crashes,
        string destinationZipPath,
        CancellationToken cancellationToken = default);

    // Winget software management
    Task<bool> IsWingetAvailableAsync(CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> InstallWingetAppsAsync(
        IEnumerable<string> wingetIds,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> UpgradeAllWingetAppsAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);

    // Driver backup, restore & old DriverStore cleanup
    Task<(bool Succeeded, string Summary)> BackupDriversAsync(
        string destinationFolder,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> RestoreDriversAsync(
        string sourceFolder,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DriverPackageInfo>> ScanOldDriverPackagesAsync(
        CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> DeleteOldDriverPackagesAsync(
        IEnumerable<string> publishedInfNames,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);

    // Disk slimming & C: top folders
    Task<IReadOnlyList<LargeFolderEntry>> ScanTopLargeFoldersAsync(
        string rootPath,
        int maxResults = 20,
        CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> RunWinSxSCleanupAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> CleanBrowserCachesAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> CleanGpuShaderCacheAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);

    // User folders (Desktop / Documents / Pictures) backup & relocation
    Task<IReadOnlyList<UserFolderInfo>> GetUserFoldersInfoAsync(
        CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> BackupUserFoldersAsync(
        IEnumerable<UserFolderKind> folders,
        string destinationRoot,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> RelocateUserFolderAsync(
        UserFolderKind folder,
        string newTargetPath,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);

    // Network utilities
    Task<PingTestResult> RunPingTestAsync(
        string host,
        int count = 4,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PingNodeBenchmark>> RunMultiNodePingBenchmarkAsync(
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WifiProfileInfo>> GetSavedWifiProfilesAsync(
        CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> ExportWifiProfilesAsync(
        string destinationFolder,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> ImportWifiProfilesAsync(
        string sourceFolder,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);

    // BSOD / Crash & Sleep diagnostics
    Task<IReadOnlyList<CrashDiagnosticEntry>> AnalyzeRecentCrashesAsync(
        int days = 30,
        CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary, string? ReportHtmlPath)> RunSleepStudyReportAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);

    // File Locksmith (Restart Manager)
    Task<IReadOnlyList<FileLockProcessInfo>> FindLockingProcessesAsync(
        string filePath,
        CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> TerminateLockingProcessAsync(
        int processId,
        CancellationToken cancellationToken = default);

    // Hosts file management
    Task<(bool Succeeded, string Content, string HostsPath)> ReadHostsFileAsync(
        CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> SaveHostsFileAsync(
        string content,
        CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Summary)> RestoreHostsBackupAsync(
        CancellationToken cancellationToken = default);
}
