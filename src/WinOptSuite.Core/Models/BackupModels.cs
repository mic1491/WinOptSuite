namespace WinOptSuite.Core.Models;

public sealed class ActionSnapshot
{
    public TweakActionKind Kind { get; set; }

    // Registry snapshot
    public RegistryHiveType Hive { get; set; }
    public string KeyPath { get; set; } = "";
    public string ValueName { get; set; } = "";
    public bool ExistedBefore { get; set; }
    public bool KeyExistedBefore { get; set; }
    public string? DeleteTreeOnRevertPath { get; set; }
    public RegistryKind? PreviousKind { get; set; }
    public int? PreviousDWordValue { get; set; }
    public string? PreviousStringValue { get; set; }
    public long? PreviousQWordValue { get; set; }
    public string? PreviousBinaryBase64 { get; set; }

    // Service snapshot
    public string ServiceName { get; set; } = "";
    public ServiceStartupMode? PreviousServiceStart { get; set; }

    // Power snapshot
    public PowerActionType PowerAction { get; set; }
    public string? PreviousPowerSchemeGuid { get; set; }
    public bool? PreviousHibernateEnabled { get; set; }
    public int? PreviousMonitorTimeoutAc { get; set; }
    public int? PreviousStandbyTimeoutAc { get; set; }
    public int? PreviousUsbSuspendAc { get; set; }
    public int? PreviousUsbSuspendDc { get; set; }
    public int? PreviousCpuAcMaxState { get; set; }
    public int? PreviousCpuDcMaxState { get; set; }
    public string? ExtraStateJson { get; set; }

    public string Detail { get; set; } = "";
}

public sealed class TweakChangeRecord
{
    public string RecordId { get; set; } = Guid.NewGuid().ToString("N");
    public string BatchId { get; set; } = "";
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    public OptimizationMode Mode { get; set; }
    public string TweakId { get; set; } = "";
    public string TitleKey { get; set; } = "";
    public string Summary { get; set; } = "";
    public bool Reversible { get; set; } = true;
    public bool RequiresExplorerRestart { get; set; }
    public List<ActionSnapshot> ActionSnapshots { get; set; } = new();
    public bool IsReverted { get; set; }
    public DateTime? RevertedAtUtc { get; set; }
}

public sealed class BackupHistoryFile
{
    public int SchemaVersion { get; set; } = 1;
    public List<TweakChangeRecord> Records { get; set; } = new();
}
