namespace WinOptSuite.Core.Models;

public enum CpuArchitectureClass
{
    LegacyDualCore,
    StandardMultiCore,
    IntelHybrid,
    AmdMultiCore
}

public enum RamTier
{
    Low8GbOrLess,
    Medium,
    High16GbOrMore
}

public enum DiskMediaType
{
    Unknown,
    Hdd,
    Ssd
}

public enum FormFactor
{
    Desktop,
    Laptop
}

public sealed record OsInfo
{
    public string Name { get; init; } = "Windows";
    public string DisplayVersion { get; init; } = "";
    public int BuildNumber { get; init; }
    public bool IsWindows11 => BuildNumber >= 22000;
}

public sealed record CpuInfo
{
    public string Name { get; init; } = "Unknown CPU";
    public string Vendor { get; init; } = "";
    public int PhysicalCores { get; init; }
    public int LogicalProcessors { get; init; }
    public CpuArchitectureClass ArchitectureClass { get; init; } = CpuArchitectureClass.StandardMultiCore;
}

public sealed record RamInfo
{
    public double TotalGb { get; init; }
    public double AvailableGb { get; init; }
    public int UsedPercent { get; init; }
    public RamTier Tier { get; init; } = RamTier.Medium;
}

public sealed record DiskInfo
{
    public string Model { get; init; } = "Unknown Disk";
    public DiskMediaType MediaType { get; init; } = DiskMediaType.Unknown;
    public string BusType { get; init; } = "";
    public double SizeGb { get; init; }
    public bool IsSystemDisk { get; init; }
}

public sealed record PowerChassisInfo
{
    public FormFactor FormFactor { get; init; } = FormFactor.Desktop;
    public bool HasBattery { get; init; }
    public bool IsOnAcPower { get; init; } = true;
    public bool HibernateEnabled { get; init; }
    public string ChassisDescription { get; init; } = "";
}

public sealed record GpuInfo
{
    public string Name { get; init; } = "Unknown GPU";
    public long VramMb { get; init; }
    public string DriverVersion { get; init; } = "";
}

public sealed record HardwareProfile
{
    public OsInfo Os { get; init; } = new();
    public CpuInfo Cpu { get; init; } = new();
    public RamInfo Ram { get; init; } = new();
    public IReadOnlyList<DiskInfo> Disks { get; init; } = Array.Empty<DiskInfo>();
    public PowerChassisInfo Power { get; init; } = new();
    public IReadOnlyList<GpuInfo> Gpus { get; init; } = Array.Empty<GpuInfo>();
    public bool TrimEnabled { get; init; } = true;

    public DiskMediaType PrimaryDiskType
    {
        get
        {
            var sys = Disks.FirstOrDefault(d => d.IsSystemDisk);
            if (sys is not null && sys.MediaType != DiskMediaType.Unknown)
            {
                return sys.MediaType;
            }

            if (Disks.Any(d => d.MediaType == DiskMediaType.Ssd))
            {
                return DiskMediaType.Ssd;
            }

            if (Disks.Any(d => d.MediaType == DiskMediaType.Hdd))
            {
                return DiskMediaType.Hdd;
            }

            return DiskMediaType.Unknown;
        }
    }
}
