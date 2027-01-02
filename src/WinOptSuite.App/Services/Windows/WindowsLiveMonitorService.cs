using System.Diagnostics;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;

namespace WinOptSuite.App.Services.Windows;

/// <summary>
/// Pure driverless Windows 10/11 hardware live monitor.
/// Uses native Windows APIs, Performance Counters, Storage Reliability WMI,
/// and optional official NVIDIA nvml.dll (zero WinRing0 / zero anti-cheat conflict).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsLiveMonitorService : ILiveMonitorService
{
    private readonly IHardwareDetector _hardwareDetector;
    private readonly object _lock = new();

    private PerformanceCounter? _cpuPerfCounter;
    private PerformanceCounter? _diskReadCounter;
    private PerformanceCounter? _diskWriteCounter;
    private double _baseCpuGhz;
    private string _cachedGpuName = "";
    private bool _initialized;

    // Network delta state
    private long _prevNetRecv;
    private long _prevNetSent;
    private DateTime _prevNetSampleUtc;

    // Slow-changing cached snapshots
    private IReadOnlyList<LogicalDriveStatus> _cachedDrives = Array.Empty<LogicalDriveStatus>();
    private IReadOnlyList<DiskHealthStatus> _cachedDiskHealth = Array.Empty<DiskHealthStatus>();
    private BatteryHealthStatus _cachedBattery = new();
    private DateTime _lastSlowRefreshUtc = DateTime.MinValue;

    // Optional official NVIDIA NVML dynamic wrapper
    private readonly NvmlProbe _nvml = new();

    public WindowsLiveMonitorService(IHardwareDetector hardwareDetector)
    {
        _hardwareDetector = hardwareDetector;
    }

    public Task<LiveSystemSnapshot> CaptureSnapshotAsync(bool refreshSlowStorageAndBattery, CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            EnsureInitialized();
            cancellationToken.ThrowIfCancellationRequested();

            int cpuPct = _hardwareDetector.GetCurrentCpuUsagePercent();
            var ram = _hardwareDetector.GetCurrentRamInfo();
            double? cpuGhz = ReadCpuClockGhz();
            int? cpuTemp = ReadSafeAcpiCpuTempC();

            var (diskReadMb, diskWriteMb) = ReadDiskIoMbPerSec();
            var (netDownKb, netUpKb) = ReadNetworkKbPerSec();
            var gpu = ReadGpuLiveStatus();

            bool needSlow = refreshSlowStorageAndBattery
                || _lastSlowRefreshUtc == DateTime.MinValue
                || (DateTime.UtcNow - _lastSlowRefreshUtc) >= TimeSpan.FromSeconds(20);

            if (needSlow)
            {
                _cachedDrives = ReadLogicalDrives();
                _cachedDiskHealth = ReadDiskHealth();
                _cachedBattery = ReadBatteryHealth();
                _lastSlowRefreshUtc = DateTime.UtcNow;
            }

            return new LiveSystemSnapshot
            {
                TimestampUtc = DateTime.UtcNow,
                CpuUsagePercent = cpuPct,
                CpuClockGhz = cpuGhz,
                CpuTemperatureC = cpuTemp,
                Ram = ram,
                Gpu = gpu,
                DiskReadMbPerSec = diskReadMb,
                DiskWriteMbPerSec = diskWriteMb,
                NetDownloadKbPerSec = netDownKb,
                NetUploadKbPerSec = netUpKb,
                Drives = _cachedDrives,
                DiskHealth = _cachedDiskHealth,
                Battery = _cachedBattery
            };
        }, cancellationToken);

    private void EnsureInitialized()
    {
        lock (_lock)
        {
            if (_initialized) return;
            _initialized = true;

            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT MaxClockSpeed FROM Win32_Processor");
                foreach (ManagementObject obj in searcher.Get())
                {
                    double mhz = Convert.ToDouble(obj["MaxClockSpeed"] ?? 0);
                    if (mhz > 0)
                    {
                        _baseCpuGhz = mhz / 1000.0;
                        break;
                    }
                }
            }
            catch { }

            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController");
                foreach (ManagementObject obj in searcher.Get())
                {
                    string? n = obj["Name"]?.ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(n))
                    {
                        _cachedGpuName = n!;
                        break;
                    }
                }
            }
            catch { }

            _cpuPerfCounter = TryCreateCounter("Processor Information", "% Processor Performance", "_Total");
            _diskReadCounter = TryCreateCounter("PhysicalDisk", "Disk Read Bytes/sec", "_Total");
            _diskWriteCounter = TryCreateCounter("PhysicalDisk", "Disk Write Bytes/sec", "_Total");

            var (rx, tx) = SumActiveNetworkBytes();
            _prevNetRecv = rx;
            _prevNetSent = tx;
            _prevNetSampleUtc = DateTime.UtcNow;

            _nvml.TryInit();
        }
    }

    private double? ReadCpuClockGhz()
    {
        if (_baseCpuGhz <= 0) return null;
        try
        {
            if (_cpuPerfCounter is not null)
            {
                float perfPct = _cpuPerfCounter.NextValue();
                if (perfPct > 0)
                {
                    return Math.Round(_baseCpuGhz * (perfPct / 100.0), 2);
                }
            }
        }
        catch { }

        return Math.Round(_baseCpuGhz, 2);
    }

    private static int? ReadSafeAcpiCpuTempC()
    {
        try
        {
            var scope = new ManagementScope(@"\\.\root\wmi");
            scope.Connect();
            using var searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature"));
            foreach (ManagementObject obj in searcher.Get())
            {
                double tenthsKelvin = Convert.ToDouble(obj["CurrentTemperature"] ?? 0);
                double celsius = (tenthsKelvin / 10.0) - 273.15;
                if (celsius >= 15.0 && celsius <= 115.0)
                {
                    return (int)Math.Round(celsius);
                }
            }
        }
        catch
        {
            // Expected on many desktops or without admin rights; stay gracefully N/A.
        }

        return null;
    }

    private (double ReadMb, double WriteMb) ReadDiskIoMbPerSec()
    {
        double read = 0, write = 0;
        try
        {
            if (_diskReadCounter is not null) read = Math.Max(0, _diskReadCounter.NextValue() / (1024.0 * 1024.0));
            if (_diskWriteCounter is not null) write = Math.Max(0, _diskWriteCounter.NextValue() / (1024.0 * 1024.0));
        }
        catch { }

        return (Math.Round(read, 1), Math.Round(write, 1));
    }

    private (double DownKb, double UpKb) ReadNetworkKbPerSec()
    {
        var now = DateTime.UtcNow;
        var (rx, tx) = SumActiveNetworkBytes();
        double elapsedSec = (now - _prevNetSampleUtc).TotalSeconds;

        double downKb = 0, upKb = 0;
        if (elapsedSec > 0.2)
        {
            long dRx = Math.Max(0, rx - _prevNetRecv);
            long dTx = Math.Max(0, tx - _prevNetSent);
            downKb = dRx / 1024.0 / elapsedSec;
            upKb = dTx / 1024.0 / elapsedSec;
        }

        _prevNetRecv = rx;
        _prevNetSent = tx;
        _prevNetSampleUtc = now;
        return (Math.Round(downKb, 1), Math.Round(upKb, 1));
    }

    private static (long Recv, long Sent) SumActiveNetworkBytes()
    {
        long recv = 0, sent = 0;
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                var stats = nic.GetIPStatistics();
                recv += stats.BytesReceived;
                sent += stats.BytesSent;
            }
        }
        catch { }

        return (recv, sent);
    }

    private GpuLiveStatus ReadGpuLiveStatus()
    {
        // Prefer official NVIDIA NVML when available (fast, accurate temp/VRAM/clock/power)
        var nv = _nvml.TrySample();
        if (nv is not null)
        {
            return nv with { Name = string.IsNullOrWhiteSpace(nv.Name) ? _cachedGpuName : nv.Name };
        }

        // Driverless fallback for AMD / Intel / generic GPUs via Windows GPU Engine & Adapter Memory counters
        int? usage = TryReadWindowsGpuUsagePercent();
        double? vramUsedMb = TryReadWindowsGpuVramUsedMb();

        return new GpuLiveStatus
        {
            Name = _cachedGpuName,
            UsagePercent = usage,
            VramUsedMb = vramUsedMb
        };
    }

    private readonly List<PerformanceCounter> _gpuEngineCounters = new();
    private DateTime _lastGpuCounterRefreshUtc = DateTime.MinValue;

    private int? TryReadWindowsGpuUsagePercent()
    {
        try
        {
            bool needRebuild = _gpuEngineCounters.Count == 0
                || (DateTime.UtcNow - _lastGpuCounterRefreshUtc) >= TimeSpan.FromSeconds(30);

            if (needRebuild)
            {
                DisposeGpuCounters();
                if (!PerformanceCounterCategory.Exists("GPU Engine")) return null;
                var cat = new PerformanceCounterCategory("GPU Engine");
                foreach (var inst in cat.GetInstanceNames())
                {
                    if (!inst.Contains("engtype_3D", StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        var pc = new PerformanceCounter("GPU Engine", "Utilization Percentage", inst, readOnly: true);
                        _ = pc.NextValue(); // seed baseline for next poll
                        _gpuEngineCounters.Add(pc);
                        if (_gpuEngineCounters.Count >= 24) break;
                    }
                    catch { }
                }
                _lastGpuCounterRefreshUtc = DateTime.UtcNow;
                return null;
            }

            double sum3D = 0;
            int valid = 0;
            for (int i = _gpuEngineCounters.Count - 1; i >= 0; i--)
            {
                try
                {
                    sum3D += _gpuEngineCounters[i].NextValue();
                    valid++;
                }
                catch
                {
                    // Process exited; drop stale counter cleanly.
                    _gpuEngineCounters[i].Dispose();
                    _gpuEngineCounters.RemoveAt(i);
                }
            }

            if (valid > 0)
            {
                return (int)WinOptSuite.Core.CompatMath.Clamp(Math.Round(sum3D), 0, 100);
            }
        }
        catch { }

        return null;
    }

    private void DisposeGpuCounters()
    {
        foreach (var pc in _gpuEngineCounters)
        {
            try { pc.Dispose(); } catch { }
        }
        _gpuEngineCounters.Clear();
    }

    private static double? TryReadWindowsGpuVramUsedMb()
    {
        try
        {
            if (!PerformanceCounterCategory.Exists("GPU Adapter Memory")) return null;
            var cat = new PerformanceCounterCategory("GPU Adapter Memory");
            double maxDedicated = 0;
            foreach (var inst in cat.GetInstanceNames())
            {
                try
                {
                    using var pc = new PerformanceCounter("GPU Adapter Memory", "Dedicated Usage", inst, readOnly: true);
                    double mb = pc.NextValue() / (1024.0 * 1024.0);
                    if (mb > maxDedicated) maxDedicated = mb;
                }
                catch { }
            }

            if (maxDedicated > 0)
            {
                return Math.Round(maxDedicated, 0);
            }
        }
        catch { }

        return null;
    }

    private static List<LogicalDriveStatus> ReadLogicalDrives()
    {
        var list = new List<LogicalDriveStatus>();
        try
        {
            foreach (var d in DriveInfo.GetDrives())
            {
                if (!d.IsReady || d.DriveType != DriveType.Fixed) continue;
                list.Add(new LogicalDriveStatus
                {
                    Name = d.Name.TrimEnd('\\'),
                    Label = d.VolumeLabel ?? "",
                    TotalGb = Math.Round(d.TotalSize / (1024.0 * 1024.0 * 1024.0), 1),
                    FreeGb = Math.Round(d.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0), 1)
                });
            }
        }
        catch { }

        return list;
    }

    private static List<DiskHealthStatus> ReadDiskHealth()
    {
        var list = new List<DiskHealthStatus>();
        try
        {
            var scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
            scope.Connect();

            var diskMap = new Dictionary<string, (string Model, DiskMediaType Media)>(StringComparer.OrdinalIgnoreCase);
            using (var diskSearcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DeviceId, FriendlyName, MediaType, BusType FROM MSFT_PhysicalDisk")))
            {
                foreach (ManagementObject obj in diskSearcher.Get())
                {
                    string id = obj["DeviceId"]?.ToString() ?? "";
                    string model = obj["FriendlyName"]?.ToString()?.Trim() ?? "Disk";
                    int mediaCode = Convert.ToInt32(obj["MediaType"] ?? 0);
                    int busCode = Convert.ToInt32(obj["BusType"] ?? 0);
                    var media = mediaCode switch
                    {
                        4 => DiskMediaType.Ssd,
                        3 => DiskMediaType.Hdd,
                        _ => busCode == 17 ? DiskMediaType.Ssd : DiskMediaType.Unknown
                    };
                    if (!string.IsNullOrEmpty(id))
                    {
                        diskMap[id] = (model, media);
                    }
                }
            }

            using var relSearcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DeviceId, Wear, Temperature, PowerOnHours, ReadErrorsTotal, WriteErrorsTotal FROM MSFT_StorageReliabilityCounter"));
            foreach (ManagementObject obj in relSearcher.Get())
            {
                string id = obj["DeviceId"]?.ToString() ?? "";
                var info = diskMap.TryGetValue(id, out var found) ? found : ($"Disk {id}", DiskMediaType.Unknown);

                int? remainingLife = null;
                if (obj["Wear"] is not null)
                {
                    int wear = Convert.ToInt32(obj["Wear"]);
                    if (wear >= 0 && wear <= 100)
                    {
                        remainingLife = WinOptSuite.Core.CompatMath.Clamp(100 - wear, 0, 100);
                    }
                }

                int? tempC = null;
                if (obj["Temperature"] is not null)
                {
                    int t = Convert.ToInt32(obj["Temperature"]);
                    if (t > 0 && t < 120) tempC = t;
                }

                ulong? hours = obj["PowerOnHours"] is not null ? Convert.ToUInt64(obj["PowerOnHours"]) : null;
                ulong? readErr = obj["ReadErrorsTotal"] is not null ? Convert.ToUInt64(obj["ReadErrorsTotal"]) : null;
                ulong? writeErr = obj["WriteErrorsTotal"] is not null ? Convert.ToUInt64(obj["WriteErrorsTotal"]) : null;

                list.Add(new DiskHealthStatus
                {
                    DeviceId = id,
                    Model = info.Item1,
                    MediaType = info.Item2,
                    RemainingLifePercent = remainingLife,
                    TemperatureC = tempC,
                    PowerOnHours = hours,
                    ReadErrors = readErr,
                    WriteErrors = writeErr
                });
            }
        }
        catch { }

        return list;
    }

    private BatteryHealthStatus ReadBatteryHealth()
    {
        bool hasBattery = false;
        int chargePct = 0;
        bool onAc = _hardwareDetector.IsOnAcPower();

        try
        {
            using var batSearcher = new ManagementObjectSearcher("SELECT EstimatedChargeRemaining FROM Win32_Battery");
            foreach (ManagementObject obj in batSearcher.Get())
            {
                hasBattery = true;
                chargePct = Convert.ToInt32(obj["EstimatedChargeRemaining"] ?? 0);
                break;
            }
        }
        catch { }

        if (!hasBattery)
        {
            return new BatteryHealthStatus { HasBattery = false, IsOnAcPower = onAc };
        }

        uint? designCap = null;
        uint? fullCap = null;
        try
        {
            var scope = new ManagementScope(@"\\.\root\wmi");
            scope.Connect();

            using (var s1 = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DesignedCapacity FROM BatteryStaticData")))
            {
                foreach (ManagementObject obj in s1.Get())
                {
                    uint val = Convert.ToUInt32(obj["DesignedCapacity"] ?? 0);
                    if (val > 0) { designCap = val; break; }
                }
            }

            using (var s2 = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT FullChargedCapacity FROM BatteryFullChargedCapacity")))
            {
                foreach (ManagementObject obj in s2.Get())
                {
                    uint val = Convert.ToUInt32(obj["FullChargedCapacity"] ?? 0);
                    if (val > 0) { fullCap = val; break; }
                }
            }
        }
        catch { }

        int? healthPct = (designCap is > 0 && fullCap is > 0)
            ? (int)WinOptSuite.Core.CompatMath.Clamp(Math.Round(fullCap.Value * 100.0 / designCap.Value), 1, 100)
            : null;

        return new BatteryHealthStatus
        {
            HasBattery = true,
            ChargePercent = WinOptSuite.Core.CompatMath.Clamp(chargePct, 0, 100),
            IsOnAcPower = onAc,
            DesignCapacityMwh = designCap,
            FullChargedCapacityMwh = fullCap,
            HealthPercent = healthPct
        };
    }

    private static PerformanceCounter? TryCreateCounter(string category, string counter, string instance)
    {
        try
        {
            var pc = new PerformanceCounter(category, counter, instance, readOnly: true);
            _ = pc.NextValue();
            return pc;
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        _cpuPerfCounter?.Dispose();
        _diskReadCounter?.Dispose();
        _diskWriteCounter?.Dispose();
        DisposeGpuCounters();
        _nvml.Dispose();
    }

    /// <summary>
    /// Dynamically loads NVIDIA's official driver library nvml.dll if present.
    /// Zero external binaries or unsigned drivers required.
    /// </summary>
    private sealed class NvmlProbe : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct NvmlUtilization { public uint Gpu; public uint Memory; }

        [StructLayout(LayoutKind.Sequential)]
        private struct NvmlMemory { public ulong Total; public ulong Free; public ulong Used; }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int NvmlInitDelegate();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int NvmlShutdownDelegate();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int NvmlDeviceGetHandleByIndexDelegate(uint index, out IntPtr device);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int NvmlDeviceGetTemperatureDelegate(IntPtr device, uint sensorType, out uint temp);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int NvmlDeviceGetUtilizationRatesDelegate(IntPtr device, out NvmlUtilization util);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int NvmlDeviceGetMemoryInfoDelegate(IntPtr device, out NvmlMemory memory);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int NvmlDeviceGetClockInfoDelegate(IntPtr device, uint clockType, out uint clockMhz);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int NvmlDeviceGetPowerUsageDelegate(IntPtr device, out uint powerMw);

        private IntPtr _libHandle = IntPtr.Zero;
        private IntPtr _device = IntPtr.Zero;
        private bool _active;

        private NvmlShutdownDelegate? _shutdown;
        private NvmlDeviceGetTemperatureDelegate? _getTemp;
        private NvmlDeviceGetUtilizationRatesDelegate? _getUtil;
        private NvmlDeviceGetMemoryInfoDelegate? _getMem;
        private NvmlDeviceGetClockInfoDelegate? _getClock;
        private NvmlDeviceGetPowerUsageDelegate? _getPower;

        public void TryInit()
        {
            try
            {
                if (!NativeLibrary.TryLoad("nvml.dll", out _libHandle))
                {
                    return;
                }

                var init = GetProc<NvmlInitDelegate>("nvmlInit_v2") ?? GetProc<NvmlInitDelegate>("nvmlInit");
                var getHandle = GetProc<NvmlDeviceGetHandleByIndexDelegate>("nvmlDeviceGetHandleByIndex_v2")
                    ?? GetProc<NvmlDeviceGetHandleByIndexDelegate>("nvmlDeviceGetHandleByIndex");
                _shutdown = GetProc<NvmlShutdownDelegate>("nvmlShutdown");
                _getTemp = GetProc<NvmlDeviceGetTemperatureDelegate>("nvmlDeviceGetTemperature");
                _getUtil = GetProc<NvmlDeviceGetUtilizationRatesDelegate>("nvmlDeviceGetUtilizationRates");
                _getMem = GetProc<NvmlDeviceGetMemoryInfoDelegate>("nvmlDeviceGetMemoryInfo");
                _getClock = GetProc<NvmlDeviceGetClockInfoDelegate>("nvmlDeviceGetClockInfo");
                _getPower = GetProc<NvmlDeviceGetPowerUsageDelegate>("nvmlDeviceGetPowerUsage");

                if (init is not null && getHandle is not null && init() == 0 && getHandle(0, out _device) == 0 && _device != IntPtr.Zero)
                {
                    _active = true;
                }
            }
            catch
            {
                _active = false;
            }
        }

        public GpuLiveStatus? TrySample()
        {
            if (!_active || _device == IntPtr.Zero) return null;

            int? temp = null, util = null, clock = null;
            double? vramUsed = null, vramTotal = null, watts = null;

            try
            {
                if (_getTemp is not null && _getTemp(_device, 0, out uint t) == 0) temp = (int)t;
                if (_getUtil is not null && _getUtil(_device, out var u) == 0) util = (int)WinOptSuite.Core.CompatMath.Clamp(u.Gpu, 0, 100);
                if (_getMem is not null && _getMem(_device, out var m) == 0)
                {
                    vramUsed = Math.Round(m.Used / (1024.0 * 1024.0), 0);
                    vramTotal = Math.Round(m.Total / (1024.0 * 1024.0), 0);
                }
                if (_getClock is not null && _getClock(_device, 0, out uint c) == 0) clock = (int)c;
                if (_getPower is not null && _getPower(_device, out uint mw) == 0) watts = Math.Round(mw / 1000.0, 1);
            }
            catch
            {
                return null;
            }

            return new GpuLiveStatus
            {
                UsagePercent = util,
                VramUsedMb = vramUsed,
                VramTotalMb = vramTotal,
                TemperatureC = temp,
                ClockMhz = clock,
                PowerWatts = watts
            };
        }

        private T? GetProc<T>(string name) where T : Delegate =>
            NativeLibrary.TryGetExport(_libHandle, name, out IntPtr addr)
                ? Marshal.GetDelegateForFunctionPointer<T>(addr)
                : null;

        public void Dispose()
        {
            try
            {
                if (_active) _shutdown?.Invoke();
                if (_libHandle != IntPtr.Zero) NativeLibrary.Free(_libHandle);
            }
            catch { }
            _active = false;
            _libHandle = IntPtr.Zero;
        }
    }
}
