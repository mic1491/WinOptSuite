namespace WinOptSuite.Core.Models;

public sealed record WingetAppEntry(
    string WingetId,
    string DisplayName,
    string Category,
    string Description);

public sealed record OptimizationProfile
{
    public string ProfileName { get; init; } = "WinOptSuite Profile";
    public string Version { get; init; } = "1.5.0";
    public DateTime ExportedAtUtc { get; init; } = DateTime.UtcNow;
    public OptimizationMode Mode { get; init; } = OptimizationMode.Safe;
    public List<string> SelectedTweakIds { get; init; } = new();
    public int DesktopMonitorTimeoutMinutes { get; init; } = 15;
    public int DesktopSleepTimeoutMinutes { get; init; } = 0;
    public TraySettings? Tray { get; init; }
}

public sealed record SystemEventSummary(
    DateTime TimeLocal,
    string Source,
    int EventId,
    string Level,
    string Message);

public sealed record HealthReportData
{
    public DateTime GeneratedAtLocal { get; init; } = DateTime.Now;
    public string AppVersion { get; init; } = "v1.5.0";
    public string MachineName { get; init; } = Environment.MachineName;
    public HardwareProfile Hardware { get; init; } = new();
    public LiveSystemSnapshot Live { get; init; } = new();
    public int StartupEnabledCount { get; init; }
    public List<string> RecentMinidumps { get; init; } = new();
    public List<SystemEventSummary> RecentCriticalEvents { get; init; } = new();
}

public sealed record DriverPackageInfo
{
    public string PublishedName { get; init; } = "";
    public string OriginalName { get; init; } = "";
    public string Provider { get; init; } = "";
    public string ClassName { get; init; } = "";
    public string Version { get; init; } = "";
    public DateTime? DriverDate { get; init; }
    public bool IsSupersededOlder { get; init; }
}

public sealed record LargeFolderEntry(
    string Path,
    long SizeBytes)
{
    public double SizeGb => SizeBytes / (1024.0 * 1024.0 * 1024.0);
    public double SizeMb => SizeBytes / (1024.0 * 1024.0);
}

public enum UserFolderKind
{
    Desktop,
    Documents,
    Pictures
}

public sealed record UserFolderInfo
{
    public UserFolderKind Kind { get; init; }
    public string CurrentPath { get; init; } = "";
    public long SizeBytes { get; init; }
    public bool IsOnNonSystemDrive { get; init; }
    public double SizeMb => SizeBytes / (1024.0 * 1024.0);
}

public sealed record WifiProfileInfo(
    string Ssid,
    string Security,
    string Password);

public sealed record PingTestResult(
    string Host,
    int Sent,
    int Received,
    long MinMs,
    long AvgMs,
    long MaxMs,
    string ErrorMessage = "");

public sealed record HealthAlertItem(
    string AlertKey,
    string Severity,
    string MessageKey,
    object[] Args);

public sealed record CliLaunchOptions(
    bool StartHiddenInTray,
    bool DryRun,
    bool SilentApply,
    OptimizationMode? ApplyMode,
    string? ImportProfilePath);

public sealed record PingNodeBenchmark(
    string Label,
    string Host,
    PingTestResult Result);

public sealed record CrashDiagnosticEntry(
    DateTime TimeLocal,
    string Category,
    string Code,
    string PlainDiagnosis,
    string Details);

public sealed record FileLockProcessInfo(
    int ProcessId,
    string ProcessName,
    string Description,
    bool IsSystemProtected);
