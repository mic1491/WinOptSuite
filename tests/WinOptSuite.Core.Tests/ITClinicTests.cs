using WinOptSuite.Core.Models;
using WinOptSuite.Core.Services;

namespace WinOptSuite.Core.Tests;

public sealed class ITClinicTests
{
    [Fact]
    public void CliArgumentParser_ParsesSilentApplyAndProfileFlags()
    {
        var opts = CliArgumentParser.Parse(new[] { "--apply", "laptop8gb", "--silent", "--dry-run" });
        Assert.Equal(OptimizationMode.Laptop8Gb, opts.ApplyMode);
        Assert.True(opts.SilentApply);
        Assert.True(opts.DryRun);
        Assert.False(opts.StartHiddenInTray);

        var prof = CliArgumentParser.Parse(new[] { "--profile", @"C:\Profiles\office.json", "--silent" });
        Assert.Equal(@"C:\Profiles\office.json", prof.ImportProfilePath);
        Assert.True(prof.SilentApply);
    }

    [Fact]
    public void ProfileSerializer_RoundTripsOptimizationProfile()
    {
        var profile = new OptimizationProfile
        {
            ProfileName = "Office Laptop",
            Mode = OptimizationMode.Laptop8Gb,
            SelectedTweakIds = new List<string> { "ux_menu_delay", "ux_win11_classic_context_menu" },
            DesktopMonitorTimeoutMinutes = 10,
            DesktopSleepTimeoutMinutes = 30
        };

        string json = ProfileSerializer.Serialize(profile);
        var restored = ProfileSerializer.Deserialize(json);

        Assert.NotNull(restored);
        Assert.Equal("Office Laptop", restored!.ProfileName);
        Assert.Equal(OptimizationMode.Laptop8Gb, restored.Mode);
        Assert.Equal(2, restored.SelectedTweakIds.Count);
        Assert.Contains("ux_win11_classic_context_menu", restored.SelectedTweakIds);
    }

    [Fact]
    public void DriverStoreParser_FlagsStrictlyOlderDuplicatesAndProtectsPrinters()
    {
        const string sample = """
        Published Name:     oem10.inf
        Original Name:      nv_dispig.inf
        Provider Name:      NVIDIA
        Class Name:         Display
        Driver Version:     05/12/2026 32.0.15.6614

        Published Name:     oem4.inf
        Original Name:      nv_dispig.inf
        Provider Name:      NVIDIA
        Class Name:         Display
        Driver Version:     01/10/2025 32.0.15.5123

        Published Name:     oem20.inf
        Original Name:      hpprint.inf
        Provider Name:      HP
        Class Name:         Printer
        Driver Version:     04/01/2026 10.0.2.0

        Published Name:     oem21.inf
        Original Name:      hpprint.inf
        Provider Name:      HP
        Class Name:         Printer
        Driver Version:     01/01/2024 9.0.1.0
        """;

        var parsed = DriverStoreParser.ParsePnpUtilOutput(sample);
        Assert.Equal(4, parsed.Count);

        var nvNew = parsed.Single(p => p.PublishedName == "oem10.inf");
        var nvOld = parsed.Single(p => p.PublishedName == "oem4.inf");
        var hpOld = parsed.Single(p => p.PublishedName == "oem21.inf");

        Assert.False(nvNew.IsSupersededOlder);
        Assert.True(nvOld.IsSupersededOlder);
        // Printer class drivers must NEVER be flagged for cleanup.
        Assert.False(hpOld.IsSupersededOlder);
    }

    [Fact]
    public void HealthAlertEvaluator_DetectsLowSpaceSsdWearAndBatteryHealth()
    {
        var snap = new LiveSystemSnapshot
        {
            Drives = new List<LogicalDriveStatus>
            {
                new() { Name = @"C:\", TotalGb = 256, FreeGb = 15 },
                new() { Name = @"D:\", TotalGb = 1000, FreeGb = 600 }
            },
            DiskHealth = new List<DiskHealthStatus>
            {
                new() { Model = "NVMe SSD 1TB", MediaType = DiskMediaType.Ssd, RemainingLifePercent = 18, TemperatureC = 68 }
            },
            Battery = new BatteryHealthStatus { HasBattery = true, ChargePercent = 80, HealthPercent = 45 }
        };

        var alerts = HealthAlertEvaluator.Evaluate(snap);
        Assert.Contains(alerts, a => a.MessageKey == "alert.disk_low");
        Assert.Contains(alerts, a => a.MessageKey == "alert.ssd_life_low");
        Assert.Contains(alerts, a => a.MessageKey == "alert.ssd_temp_high");
        Assert.Contains(alerts, a => a.MessageKey == "alert.battery_health_low");
    }

    [Fact]
    public void HealthReportBuilder_GeneratesBrandedHtmlReport()
    {
        var html = HealthReportBuilder.BuildHtml(new HealthReportData
        {
            MachineName = "CLINIC-PC",
            AppVersion = "v1.5.0",
            StartupEnabledCount = 5
        });

        Assert.Contains("<!DOCTYPE html>", html);
        Assert.Contains("Matt@it診療室", html);
        Assert.Contains("CLINIC-PC", html);
        Assert.Contains("v1.5.0", html);
    }

    [Fact]
    public void EsportsGamingMode_EnablesGpuAndNetworkTweaksWhileProtectingGamingLaptopHibernation()
    {
        var gamingLaptop = new HardwareProfile
        {
            Cpu = new CpuInfo { Name = "Intel Core i9-14900HX", PhysicalCores = 24, LogicalProcessors = 32, ArchitectureClass = CpuArchitectureClass.IntelHybrid },
            Ram = new RamInfo { TotalGb = 32, Tier = RamTier.High16GbOrMore },
            Power = new PowerChassisInfo { HasBattery = true, FormFactor = FormFactor.Laptop, HibernateEnabled = true },
            Disks = new[] { new DiskInfo { MediaType = DiskMediaType.Ssd, IsSystemDisk = true } }
        };

        var evals = HardwareAdvisor.EvaluateTweaks(OptimizationMode.EsportsGaming, gamingLaptop, TweakCatalog.All)
            .ToDictionary(e => e.Definition.Id);

        Assert.True(evals["gpu_msi_mode"].IsRecommendedChecked);
        Assert.True(evals["gpu_hags_enable"].IsRecommendedChecked);
        Assert.True(evals["gpu_windowed_optimizations"].IsRecommendedChecked);
        Assert.True(evals["game_mmcss_priority"].IsRecommendedChecked);
        Assert.True(evals["net_disable_throttling"].IsRecommendedChecked);
        Assert.True(evals["net_tcp_autotuning"].IsRecommendedChecked);
        Assert.True(evals["net_disable_nagle"].IsRecommendedChecked);
        Assert.True(evals["net_disable_nic_powersave"].IsRecommendedChecked);
        Assert.True(evals["pwr_laptop_dual_mode"].IsRecommendedChecked);
        // Gaming laptops must STILL never disable hibernation by default!
        Assert.False(evals["pwr_disable_hibernation"].IsRecommendedChecked);
    }
}
