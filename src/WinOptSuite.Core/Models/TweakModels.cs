namespace WinOptSuite.Core.Models;

public enum TweakCategory
{
    Background,
    VisualUx,
    PrivacyConsumer,
    Services,
    Disk,
    Power,
    GamingGpu,
    Network,
    Cleanup
}

public enum TweakRisk
{
    Safe,
    Moderate,
    Caution
}

public enum RegistryHiveType
{
    Hkcu,
    Hklm
}

public enum RegistryKind
{
    DWord,
    String,
    QWord,
    ExpandString,
    Binary
}

public enum ServiceStartupMode
{
    Automatic = 2,
    Manual = 3,
    Disabled = 4
}

public enum PowerActionType
{
    LaptopAcHighBatteryBalanced,
    DesktopHighPerformance,
    DesktopUltimatePerformance,
    DisableHibernation,
    EnableHibernation,
    DisableUsbSelectiveSuspend,
    DesktopScreenAndSleepTimers,
    DisablePcieAspm,
    EnableGpuMsiMode,
    OptimizeTcpAutoTuning,
    DisableNagleAlgorithm,
    DisableNicPowerSaving,
    LaptopForceHibernateDisableSleep
}

public enum TweakActionKind
{
    RegistrySet,
    RegistrySubkeyCreate,
    ServiceStartup,
    PowerConfig,
    TempCleanup
}

public sealed record TweakActionSpec
{
    public TweakActionKind Kind { get; init; }

    // Registry action fields
    public RegistryHiveType Hive { get; init; }
    public string KeyPath { get; init; } = "";
    public string ValueName { get; init; } = "";
    public RegistryKind ValueKind { get; init; } = RegistryKind.DWord;
    public int? DWordValue { get; init; }
    public string? StringValue { get; init; }
    public string? DeleteTreeOnRevertPath { get; init; }

    // Service action fields
    public string ServiceName { get; init; } = "";
    public ServiceStartupMode StartupMode { get; init; } = ServiceStartupMode.Manual;
    public bool StopIfRunning { get; init; } = true;

    // Power action fields
    public PowerActionType PowerAction { get; init; }

    public static TweakActionSpec SetRegDWord(RegistryHiveType hive, string keyPath, string valueName, int value) =>
        new()
        {
            Kind = TweakActionKind.RegistrySet,
            Hive = hive,
            KeyPath = keyPath,
            ValueName = valueName,
            ValueKind = RegistryKind.DWord,
            DWordValue = value
        };

    public static TweakActionSpec SetRegString(RegistryHiveType hive, string keyPath, string valueName, string value) =>
        new()
        {
            Kind = TweakActionKind.RegistrySet,
            Hive = hive,
            KeyPath = keyPath,
            ValueName = valueName,
            ValueKind = RegistryKind.String,
            StringValue = value
        };

    public static TweakActionSpec CreateRegSubkeyWithDefault(RegistryHiveType hive, string keyPath, string defaultValue, string deleteTreeOnRevertPath) =>
        new()
        {
            Kind = TweakActionKind.RegistrySubkeyCreate,
            Hive = hive,
            KeyPath = keyPath,
            ValueName = "",
            ValueKind = RegistryKind.String,
            StringValue = defaultValue,
            DeleteTreeOnRevertPath = deleteTreeOnRevertPath
        };

    public static TweakActionSpec SetService(string serviceName, ServiceStartupMode mode, bool stopIfRunning = true) =>
        new()
        {
            Kind = TweakActionKind.ServiceStartup,
            ServiceName = serviceName,
            StartupMode = mode,
            StopIfRunning = stopIfRunning
        };

    public static TweakActionSpec SetPower(PowerActionType powerAction) =>
        new()
        {
            Kind = TweakActionKind.PowerConfig,
            PowerAction = powerAction
        };

    public static TweakActionSpec CleanTemp() =>
        new()
        {
            Kind = TweakActionKind.TempCleanup
        };
}

public sealed record TweakDefinition
{
    public string Id { get; init; } = "";
    public string TitleKey { get; init; } = "";
    public string DescriptionKey { get; init; } = "";
    public TweakCategory Category { get; init; }
    public TweakRisk Risk { get; init; } = TweakRisk.Safe;
    public bool Reversible { get; init; } = true;
    public bool RequiresAdmin { get; init; }
    public bool RequiresExplorerRestart { get; init; }
    public ISet<OptimizationMode> DefaultModes { get; init; } = new HashSet<OptimizationMode>();
    public IReadOnlyList<TweakActionSpec> Actions { get; init; } = Array.Empty<TweakActionSpec>();
}

public sealed record EvaluatedTweak
{
    public TweakDefinition Definition { get; init; } = new();
    public bool IsRecommendedChecked { get; init; }
    public bool IsApplicable { get; init; } = true;
    public string? ReasonKey { get; init; }
    public string? WarningKey { get; init; }
}
