namespace WinOptSuite.Core.Models;

public sealed record LogicalDriveStatus
{
    public string Name { get; init; } = "";
    public string Label { get; init; } = "";
    public double TotalGb { get; init; }
    public double FreeGb { get; init; }
    public int UsedPercent => TotalGb <= 0 ? 0 : (int)WinOptSuite.Core.CompatMath.Clamp(Math.Round((TotalGb - FreeGb) * 100.0 / TotalGb), 0, 100);
}

public sealed record DiskHealthStatus
{
    public string DeviceId { get; init; } = "";
    public string Model { get; init; } = "";
    public DiskMediaType MediaType { get; init; }
    public int? RemainingLifePercent { get; init; }
    public int? TemperatureC { get; init; }
    public ulong? PowerOnHours { get; init; }
    public ulong? ReadErrors { get; init; }
    public ulong? WriteErrors { get; init; }
}

public sealed record BatteryHealthStatus
{
    public bool HasBattery { get; init; }
    public int ChargePercent { get; init; }
    public bool IsOnAcPower { get; init; }
    public int? HealthPercent { get; init; }
    public uint? DesignCapacityMwh { get; init; }
    public uint? FullChargedCapacityMwh { get; init; }
}

public sealed record GpuLiveStatus
{
    public string Name { get; init; } = "";
    public int? UsagePercent { get; init; }
    public double? VramUsedMb { get; init; }
    public double? VramTotalMb { get; init; }
    public int? TemperatureC { get; init; }
    public int? ClockMhz { get; init; }
    public double? PowerWatts { get; init; }
}

public sealed record LiveSystemSnapshot
{
    public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;
    public int CpuUsagePercent { get; init; }
    public double? CpuClockGhz { get; init; }
    public int? CpuTemperatureC { get; init; }
    public RamInfo Ram { get; init; } = new();
    public GpuLiveStatus Gpu { get; init; } = new();
    public double DiskReadMbPerSec { get; init; }
    public double DiskWriteMbPerSec { get; init; }
    public double NetDownloadKbPerSec { get; init; }
    public double NetUploadKbPerSec { get; init; }
    public IReadOnlyList<LogicalDriveStatus> Drives { get; init; } = Array.Empty<LogicalDriveStatus>();
    public IReadOnlyList<DiskHealthStatus> DiskHealth { get; init; } = Array.Empty<DiskHealthStatus>();
    public BatteryHealthStatus Battery { get; init; } = new();
}

public enum DnsPreset
{
    AutomaticDhcp,
    Cloudflare,
    Google,
    Quad9
}
