namespace WinOptSuite.Core.Models;

public enum TrayDisplayMode
{
    RamOnly,
    SingleStackedCpuRam,
    DualSideBySideCpuRam
}

public sealed class TraySettings
{
    public TrayDisplayMode DisplayMode { get; set; } = TrayDisplayMode.DualSideBySideCpuRam;
    public bool EnableScheduledClean { get; set; }
    public int ScheduledIntervalMinutes { get; set; } = 30;
    public bool EnableThresholdAutoClean { get; set; }
    public int ThresholdPercent { get; set; } = 80;
    public int CooldownMinutes { get; set; } = 5;
    public bool CleanStandbyList { get; set; }
    public bool StartWithWindowsHidden { get; set; }
    public bool MinimizeToTrayOnClose { get; set; } = true;
    public bool AutoSwitchLaptopPowerOnAcChange { get; set; } = true;
    public bool EnableHealthAlerts { get; set; } = true;
    public bool EnableGameFocusMode { get; set; }
}

public sealed class AppSettings
{
    public string Language { get; set; } = "zh-TW";
    public bool DarkMode { get; set; }
    public int DesktopMonitorTimeoutMinutes { get; set; } = 15;
    public int DesktopSleepTimeoutMinutes { get; set; } = 0;
    public bool CreateRestorePointBeforeApply { get; set; } = true;
    public bool DryRunMode { get; set; }
    public bool TrayDefaultsInitialized { get; set; }
    public TraySettings Tray { get; set; } = new();
}
