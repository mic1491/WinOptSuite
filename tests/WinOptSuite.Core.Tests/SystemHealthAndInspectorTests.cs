using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;
using WinOptSuite.Core.Services;
using Xunit;

namespace WinOptSuite.Core.Tests;

public sealed class SystemHealthAndInspectorTests
{
    private sealed class FakeRegistry : IRegistryService
    {
        private readonly Dictionary<(RegistryHiveType, string, string), RegistryValueReadResult> _vals = new();
        private readonly HashSet<(RegistryHiveType, string)> _keys = new();

        public void SeedDWord(RegistryHiveType hive, string path, string name, int val) =>
            _vals[(hive, path, name)] = new RegistryValueReadResult { Exists = true, Kind = RegistryKind.DWord, DWordValue = val };

        public void SeedKey(RegistryHiveType hive, string path) => _keys.Add((hive, path));

        public bool SubKeyExists(RegistryHiveType hive, string keyPath) => _keys.Contains((hive, keyPath));
        public RegistryValueReadResult ReadValue(RegistryHiveType hive, string keyPath, string valueName) =>
            _vals.TryGetValue((hive, keyPath, valueName), out var r) ? r : new RegistryValueReadResult { Exists = false };

        public void WriteValue(RegistryHiveType hive, string keyPath, string valueName, RegistryKind kind, int? dwordValue = null, string? stringValue = null, long? qwordValue = null, byte[]? binaryValue = null) { }
        public void DeleteValue(RegistryHiveType hive, string keyPath, string valueName) { }
        public void DeleteSubKeyTree(RegistryHiveType hive, string keyPath) { }
        public void BroadcastSettingsChanged() { }
        public void RestartExplorer() { }
    }

    private sealed class FakeServices : IServiceControlService
    {
        private readonly Dictionary<string, ServiceStartupMode> _modes = new(StringComparer.OrdinalIgnoreCase);
        public void Seed(string name, ServiceStartupMode mode) => _modes[name] = mode;
        public ServiceStartupMode? GetStartupMode(string serviceName) => _modes.TryGetValue(serviceName, out var m) ? m : null;
        public void SetStartupMode(string serviceName, ServiceStartupMode mode, bool stopIfRunning = true) { }
    }

    private static HardwareProfile MakeProfile(double ramGb = 16, int ramUsedPct = 45, bool isLaptop = false, bool hibEnabled = true, bool trimOn = true) =>
        new()
        {
            Os = new OsInfo { Name = "Windows 11 Pro", BuildNumber = 26100 },
            Cpu = new CpuInfo { Name = "AMD Ryzen 7 7800X3D", PhysicalCores = 8, LogicalProcessors = 16 },
            Ram = new RamInfo { TotalGb = ramGb, AvailableGb = ramGb * (100 - ramUsedPct) / 100.0, UsedPercent = ramUsedPct },
            Power = new PowerChassisInfo { HasBattery = isLaptop, FormFactor = isLaptop ? FormFactor.Laptop : FormFactor.Desktop, HibernateEnabled = hibEnabled },
            Disks = new List<DiskInfo> { new() { IsSystemDisk = true, MediaType = DiskMediaType.Ssd, SizeGb = 1000 } },
            TrimEnabled = trimOn
        };

    [Fact]
    public void SystemHealthScorer_HealthyDesktop_Scores100Excellent()
    {
        var profile = MakeProfile(ramGb: 32, ramUsedPct: 35, isLaptop: false, trimOn: true);
        var res = SystemHealthScorer.Evaluate(profile, enabledStartupCount: 4, systemDriveFreeGb: 180, recentCrashCount: 0);

        Assert.Equal(100, res.Score);
        Assert.Equal("health.grade_excellent", res.GradeKey);
        Assert.Empty(res.Findings);
    }

    [Fact]
    public void SystemHealthScorer_Troubled8GbLaptop_DeductsPointsAndListsFindings()
    {
        var profile = MakeProfile(ramGb: 8, ramUsedPct: 88, isLaptop: true, hibEnabled: false, trimOn: false);
        var res = SystemHealthScorer.Evaluate(profile, enabledStartupCount: 15, systemDriveFreeGb: 10.5, recentCrashCount: 3);

        Assert.True(res.Score < 50);
        Assert.Equal("health.grade_attention", res.GradeKey);
        Assert.Contains(res.Findings, f => f.MessageKey == "health.issue_ram_high");
        Assert.Contains(res.Findings, f => f.MessageKey == "health.issue_startup_high");
        Assert.Contains(res.Findings, f => f.MessageKey == "health.issue_trim_off");
        Assert.Contains(res.Findings, f => f.MessageKey == "health.issue_disk_crit");
        Assert.Contains(res.Findings, f => f.MessageKey == "health.issue_laptop_hib_off");
        Assert.Contains(res.Findings, f => f.MessageKey == "health.issue_crashes");
    }

    [Fact]
    public void TweakStateInspector_DetectsAppliedNotAppliedAndPartialStates()
    {
        var reg = new FakeRegistry();
        var svc = new FakeServices();

        var def = new TweakDefinition
        {
            Id = "test_multi",
            Category = TweakCategory.VisualUx,
            TitleKey = "t",
            DescriptionKey = "d",
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(RegistryHiveType.Hkcu, @"Software\Test", "ValA", 1),
                TweakActionSpec.SetService("DiagTrack", ServiceStartupMode.Manual)
            }
        };

        Assert.Equal(TweakCurrentState.NotApplied, TweakStateInspector.Inspect(def, reg, svc));

        reg.SeedDWord(RegistryHiveType.Hkcu, @"Software\Test", "ValA", 1);
        svc.Seed("DiagTrack", ServiceStartupMode.Automatic);
        Assert.Equal(TweakCurrentState.Partial, TweakStateInspector.Inspect(def, reg, svc));

        svc.Seed("DiagTrack", ServiceStartupMode.Disabled);
        Assert.Equal(TweakCurrentState.Applied, TweakStateInspector.Inspect(def, reg, svc));
    }

    [Fact]
    public void TweakStateInspector_DetectsLaptopForceHibernateState()
    {
        var reg = new FakeRegistry();
        var svc = new FakeServices();
        var laptopHib = MakeProfile(ramGb: 8, isLaptop: true, hibEnabled: true);
        var def = TweakCatalog.All.First(t => t.Id == "pwr_laptop_force_hibernate_disable_sleep");

        Assert.Equal(TweakCurrentState.NotApplied, TweakStateInspector.Inspect(def, reg, svc, laptopHib));

        reg.SeedDWord(RegistryHiveType.Hklm, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FlyoutMenuSettings", "ShowSleepOption", 0);
        Assert.Equal(TweakCurrentState.Applied, TweakStateInspector.Inspect(def, reg, svc, laptopHib));
    }

    [Theory]
    [InlineData(WingetPreset.OfficeEssentials)]
    [InlineData(WingetPreset.GamingPack)]
    [InlineData(WingetPreset.DevPack)]
    public void WingetCatalog_AllPresetsReferenceValidCatalogEntries(WingetPreset preset)
    {
        var ids = WingetCatalog.GetPresetIds(preset);
        Assert.NotEmpty(ids);
        var catalogIds = new HashSet<string>(WingetCatalog.CommonApps.Select(a => a.WingetId), StringComparer.OrdinalIgnoreCase);
        foreach (var id in ids)
        {
            Assert.Contains(id, catalogIds);
        }
    }
}
