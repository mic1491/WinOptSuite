using System.Management;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;
using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;
using WinOptSuite.Core.Services;

namespace WinOptSuite.App.Services.Windows;

[SupportedOSPlatform("windows")]
public sealed class WindowsHardwareDetector : IHardwareDetector
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;

        public ulong ToUInt64() => ((ulong)dwHighDateTime << 32) | dwLowDateTime;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FILETIME lpIdleTime, out FILETIME lpKernelTime, out FILETIME lpUserTime);

    private readonly object _cpuLock = new();
    private bool _hasCpuSample;
    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;

    public WindowsHardwareDetector()
    {
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            _prevIdle = idle.ToUInt64();
            _prevKernel = kernel.ToUInt64();
            _prevUser = user.ToUInt64();
            _hasCpuSample = true;
        }
    }

    public Task<HardwareProfile> DetectAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            var os = DetectOs();
            var cpu = DetectCpu();
            var ram = GetCurrentRamInfo();
            var disks = DetectDisks();
            bool trimEnabled = DetectTrimEnabled();
            var power = DetectPowerAndChassis();
            var gpus = DetectGpus();

            return new HardwareProfile
            {
                Os = os,
                Cpu = cpu,
                Ram = ram,
                Disks = disks,
                Power = power,
                Gpus = gpus,
                TrimEnabled = trimEnabled
            };
        }, cancellationToken);

    public RamInfo GetCurrentRamInfo()
    {
        var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (GlobalMemoryStatusEx(ref status))
        {
            double totalGb = status.ullTotalPhys / (1024d * 1024d * 1024d);
            double availGb = status.ullAvailPhys / (1024d * 1024d * 1024d);
            int usedPercent = (int)WinOptSuite.Core.CompatMath.Clamp(status.dwMemoryLoad, 0, 100);
            return new RamInfo
            {
                TotalGb = Math.Round(totalGb, 2),
                AvailableGb = Math.Round(availGb, 2),
                UsedPercent = usedPercent,
                Tier = HardwareAdvisor.ClassifyRam(totalGb)
            };
        }

        return new RamInfo();
    }

    public int GetCurrentCpuUsagePercent()
    {
        lock (_cpuLock)
        {
            if (!GetSystemTimes(out var idle, out var kernel, out var user))
            {
                return 0;
            }

            ulong curIdle = idle.ToUInt64();
            ulong curKernel = kernel.ToUInt64();
            ulong curUser = user.ToUInt64();

            if (!_hasCpuSample)
            {
                _prevIdle = curIdle;
                _prevKernel = curKernel;
                _prevUser = curUser;
                _hasCpuSample = true;
                return 0;
            }

            int pct = CpuUsageCalculator.ComputeUsagePercent(_prevIdle, _prevKernel, _prevUser, curIdle, curKernel, curUser);
            _prevIdle = curIdle;
            _prevKernel = curKernel;
            _prevUser = curUser;
            return pct;
        }
    }

    public bool IsOnAcPower()
    {
        if (GetSystemPowerStatus(out var status))
        {
            return status.ACLineStatus != 0;
        }

        return true;
    }

    private static OsInfo DetectOs()
    {
        try
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            string buildStr = key?.GetValue("CurrentBuildNumber")?.ToString() ?? "0";
            int.TryParse(buildStr, out int build);
            string displayVersion = key?.GetValue("DisplayVersion")?.ToString()
                ?? key?.GetValue("ReleaseId")?.ToString()
                ?? "";
            string productName = key?.GetValue("ProductName")?.ToString() ?? "Windows";

            // Microsoft keeps ProductName as "Windows 10 ..." even on Windows 11 builds >= 22000.
            string normalizedName = build >= 22000
                ? WinOptSuite.Core.Net48Extensions.Replace(productName, "Windows 10", "Windows 11", StringComparison.OrdinalIgnoreCase)
                : productName;

            return new OsInfo
            {
                Name = normalizedName,
                DisplayVersion = displayVersion,
                BuildNumber = build
            };
        }
        catch
        {
            return new OsInfo { Name = Environment.OSVersion.VersionString, BuildNumber = Environment.OSVersion.Version.Build };
        }
    }

    private static CpuInfo DetectCpu()
    {
        string name = "Unknown CPU";
        string vendor = "";
        int cores = 0;
        int logical = Environment.ProcessorCount;

        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, Manufacturer, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor");
            foreach (ManagementObject obj in searcher.Get())
            {
                name = obj["Name"]?.ToString()?.Trim() ?? name;
                vendor = obj["Manufacturer"]?.ToString()?.Trim() ?? vendor;
                cores += Convert.ToInt32(obj["NumberOfCores"] ?? 0);
                int lp = Convert.ToInt32(obj["NumberOfLogicalProcessors"] ?? 0);
                if (lp > 0)
                {
                    logical = lp;
                }
            }
        }
        catch
        {
            // Fallback to environment core estimate.
        }

        if (cores <= 0)
        {
            cores = logical;
        }

        return new CpuInfo
        {
            Name = name,
            Vendor = vendor,
            PhysicalCores = cores,
            LogicalProcessors = logical,
            ArchitectureClass = HardwareAdvisor.ClassifyCpu(name, cores, logical)
        };
    }

    private static List<DiskInfo> DetectDisks()
    {
        var results = new List<DiskInfo>();
        int? systemDiskNumber = DetectSystemDiskNumber();

        try
        {
            var scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
            scope.Connect();
            using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DeviceId, FriendlyName, MediaType, BusType, Size FROM MSFT_PhysicalDisk"));
            foreach (ManagementObject obj in searcher.Get())
            {
                string devId = obj["DeviceId"]?.ToString() ?? "";
                int.TryParse(devId, out int diskNum);
                string model = obj["FriendlyName"]?.ToString()?.Trim() ?? "Disk";
                int mediaCode = Convert.ToInt32(obj["MediaType"] ?? 0);
                int busCode = Convert.ToInt32(obj["BusType"] ?? 0);
                double sizeGb = Convert.ToDouble(obj["Size"] ?? 0) / (1024d * 1024d * 1024d);

                var mediaType = mediaCode switch
                {
                    4 => DiskMediaType.Ssd,
                    3 => DiskMediaType.Hdd,
                    _ => busCode == 17 ? DiskMediaType.Ssd : DiskMediaType.Unknown // 17 = NVMe
                };

                string busType = busCode switch
                {
                    17 => "NVMe",
                    11 => "SATA",
                    7 => "USB",
                    3 => "ATA",
                    _ => $"Bus {busCode}"
                };

                results.Add(new DiskInfo
                {
                    Model = model,
                    MediaType = mediaType,
                    BusType = busType,
                    SizeGb = Math.Round(sizeGb, 1),
                    IsSystemDisk = systemDiskNumber.HasValue && diskNum == systemDiskNumber.Value
                });
            }
        }
        catch
        {
            // Fallback below.
        }

        if (results.Count == 0)
        {
            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT Index, Model, MediaType, InterfaceType, Size FROM Win32_DiskDrive");
                foreach (ManagementObject obj in searcher.Get())
                {
                    int idx = Convert.ToInt32(obj["Index"] ?? -1);
                    string model = obj["Model"]?.ToString()?.Trim() ?? "Disk";
                    string bus = obj["InterfaceType"]?.ToString()?.Trim() ?? "";
                    double sizeGb = Convert.ToDouble(obj["Size"] ?? 0) / (1024d * 1024d * 1024d);
                    var media = model.Contains("SSD", StringComparison.OrdinalIgnoreCase)
                        || model.Contains("NVMe", StringComparison.OrdinalIgnoreCase)
                        ? DiskMediaType.Ssd
                        : DiskMediaType.Unknown;

                    results.Add(new DiskInfo
                    {
                        Model = model,
                        MediaType = media,
                        BusType = bus,
                        SizeGb = Math.Round(sizeGb, 1),
                        IsSystemDisk = idx == 0
                    });
                }
            }
            catch
            {
                // Ignore WMI failure.
            }
        }

        if (results.Count > 0 && !results.Any(d => d.IsSystemDisk))
        {
            results[0] = results[0] with { IsSystemDisk = true };
        }

        return results;
    }

    private static int? DetectSystemDiskNumber()
    {
        try
        {
            string sysRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            char driveLetter = char.ToUpperInvariant(sysRoot[0]);

            var scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
            scope.Connect();
            using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery($"SELECT DiskNumber, DriveLetter FROM MSFT_Partition WHERE DriveLetter = '{driveLetter}'"));
            foreach (ManagementObject obj in searcher.Get())
            {
                return Convert.ToInt32(obj["DiskNumber"]);
            }
        }
        catch
        {
            // Ignore; caller falls back.
        }

        return null;
    }

    private static bool DetectTrimEnabled()
    {
        try
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = hklm.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\FileSystem");
            var val = key?.GetValue("NtfsDisableDeleteNotify");
            if (val is int intVal)
            {
                return intVal == 0;
            }
        }
        catch
        {
            // Default assume enabled.
        }

        return true;
    }

    private static PowerChassisInfo DetectPowerAndChassis()
    {
        bool hasBattery = false;
        bool isOnAc = true;
        string chassisDesc = "";

        if (GetSystemPowerStatus(out var powerStatus))
        {
            isOnAc = powerStatus.ACLineStatus != 0;
            // BatteryFlag 128 = No system battery, 255 = Unknown
            if (powerStatus.BatteryFlag != 128 && powerStatus.BatteryFlag != 255)
            {
                hasBattery = true;
            }
        }

        try
        {
            using var batSearcher = new ManagementObjectSearcher("SELECT DeviceID FROM Win32_Battery");
            if (batSearcher.Get().Count > 0)
            {
                hasBattery = true;
            }
        }
        catch
        {
            // Ignore.
        }

        bool chassisIsPortable = false;
        try
        {
            using var encSearcher = new ManagementObjectSearcher("SELECT ChassisTypes FROM Win32_SystemEnclosure");
            foreach (ManagementObject obj in encSearcher.Get())
            {
                if (obj["ChassisTypes"] is ushort[] types && types.Length > 0)
                {
                    ushort t = types[0];
                    // 8=Portable, 9=Laptop, 10=Notebook, 11=Hand Held, 14=Sub Notebook, 30=Tablet, 31=Convertible, 32=Detachable
                    chassisIsPortable = t is 8 or 9 or 10 or 11 or 14 or 30 or 31 or 32;
                    chassisDesc = $"ChassisType={t}";
                    break;
                }
            }
        }
        catch
        {
            // Ignore.
        }

        string sysDrive = Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";
        bool hibernateEnabled = File.Exists(Path.Combine(sysDrive, "hiberfil.sys"));

        return new PowerChassisInfo
        {
            FormFactor = (hasBattery || chassisIsPortable) ? FormFactor.Laptop : FormFactor.Desktop,
            HasBattery = hasBattery,
            IsOnAcPower = isOnAc,
            HibernateEnabled = hibernateEnabled,
            ChassisDescription = chassisDesc
        };
    }

    private static List<GpuInfo> DetectGpus()
    {
        var list = new List<GpuInfo>();
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, AdapterRAM, DriverVersion FROM Win32_VideoController");
            foreach (ManagementObject obj in searcher.Get())
            {
                string name = obj["Name"]?.ToString()?.Trim() ?? "GPU";
                long ramBytes = 0;
                try
                {
                    ramBytes = Convert.ToInt64(obj["AdapterRAM"] ?? 0);
                }
                catch
                {
                    ramBytes = 0;
                }

                list.Add(new GpuInfo
                {
                    Name = name,
                    VramMb = ramBytes > 0 ? ramBytes / (1024 * 1024) : 0,
                    DriverVersion = obj["DriverVersion"]?.ToString()?.Trim() ?? ""
                });
            }
        }
        catch
        {
            // Ignore.
        }

        return list;
    }
}
