using WinOptSuite.Core.Models;
using WinOptSuite.Core.Services;

namespace WinOptSuite.Core.Tests;

public sealed class HardwareAdvisorTests
{
    [Theory]
    [InlineData("12th Gen Intel(R) Core(TM) i7-12700H", 14, 20, CpuArchitectureClass.IntelHybrid)]
    [InlineData("13th Gen Intel(R) Core(TM) i5-13600K", 14, 20, CpuArchitectureClass.IntelHybrid)]
    [InlineData("Intel(R) Core(TM) i9-14900K", 24, 32, CpuArchitectureClass.IntelHybrid)]
    [InlineData("Intel(R) Core(TM) Ultra 7 155H", 16, 22, CpuArchitectureClass.IntelHybrid)]
    [InlineData("Intel(R) N100", 4, 4, CpuArchitectureClass.IntelHybrid)]
    [InlineData("Intel(R) Xeon(R) W-Custom", 10, 14, CpuArchitectureClass.IntelHybrid)]
    [InlineData("AMD Ryzen 7 7800X3D 8-Core Processor", 8, 16, CpuArchitectureClass.AmdMultiCore)]
    [InlineData("AMD Ryzen 5 5600", 6, 12, CpuArchitectureClass.AmdMultiCore)]
    [InlineData("Intel(R) Core(TM) i3-6100 CPU @ 3.70GHz", 2, 4, CpuArchitectureClass.LegacyDualCore)]
    [InlineData("Intel(R) Celeron(R) N4020 CPU @ 1.10GHz", 2, 2, CpuArchitectureClass.LegacyDualCore)]
    [InlineData("Intel(R) Core(TM) i5-10400 CPU @ 2.90GHz", 6, 12, CpuArchitectureClass.StandardMultiCore)]
    public void ClassifyCpu_DetectsExpectedArchitecture(string name, int cores, int threads, CpuArchitectureClass expected)
    {
        var result = HardwareAdvisor.ClassifyCpu(name, cores, threads);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(7.85, RamTier.Low8GbOrLess)]
    [InlineData(8.0, RamTier.Low8GbOrLess)]
    [InlineData(8.5, RamTier.Low8GbOrLess)]
    [InlineData(12.0, RamTier.Medium)]
    [InlineData(15.7, RamTier.High16GbOrMore)]
    [InlineData(31.8, RamTier.High16GbOrMore)]
    public void ClassifyRam_HandlesRealWorldReportedSizes(double totalGb, RamTier expected)
    {
        Assert.Equal(expected, HardwareAdvisor.ClassifyRam(totalGb));
    }

    [Fact]
    public void RecommendMode_MatchesHardwareProfiles()
    {
        var laptop8Gb = MakeProfile(FormFactor.Laptop, hasBattery: true, ramGb: 7.85, DiskMediaType.Ssd);
        var laptop16Gb = MakeProfile(FormFactor.Laptop, hasBattery: true, ramGb: 15.7, DiskMediaType.Ssd);
        var desktop16Gb = MakeProfile(FormFactor.Desktop, hasBattery: false, ramGb: 15.7, DiskMediaType.Ssd);
        var desktop8Gb = MakeProfile(FormFactor.Desktop, hasBattery: false, ramGb: 7.9, DiskMediaType.Hdd);

        Assert.Equal(OptimizationMode.Laptop8Gb, HardwareAdvisor.RecommendMode(laptop8Gb));
        Assert.Equal(OptimizationMode.Safe, HardwareAdvisor.RecommendMode(laptop16Gb));
        Assert.Equal(OptimizationMode.DesktopPerformance, HardwareAdvisor.RecommendMode(desktop16Gb));
        Assert.Equal(OptimizationMode.DesktopPerformance, HardwareAdvisor.RecommendMode(desktop8Gb));
    }

    [Fact]
    public void EvaluateTweaks_SsdKeepsIndexAndSysMain_HddSetsManual()
    {
        var ssdProfile = MakeProfile(FormFactor.Desktop, false, 15.8, DiskMediaType.Ssd, trimEnabled: true);
        var ssdEval = HardwareAdvisor.EvaluateTweaks(OptimizationMode.DesktopPerformance, ssdProfile, TweakCatalog.All)
            .ToDictionary(e => e.Definition.Id);

        Assert.False(ssdEval["disk_hdd_sysmain_manual"].IsRecommendedChecked);
        Assert.False(ssdEval["disk_hdd_sysmain_manual"].IsApplicable);
        Assert.False(ssdEval["disk_hdd_search_manual"].IsRecommendedChecked);
        Assert.False(ssdEval["disk_hdd_search_manual"].IsApplicable);
        Assert.True(ssdEval["disk_ssd_trim_ensure"].IsApplicable);
        Assert.False(ssdEval["disk_ssd_trim_ensure"].IsRecommendedChecked); // already enabled

        var ssdNoTrim = ssdProfile with { TrimEnabled = false };
        var ssdNoTrimEval = HardwareAdvisor.EvaluateTweaks(OptimizationMode.DesktopPerformance, ssdNoTrim, TweakCatalog.All)
            .ToDictionary(e => e.Definition.Id);
        Assert.True(ssdNoTrimEval["disk_ssd_trim_ensure"].IsRecommendedChecked);

        var hddProfile = MakeProfile(FormFactor.Laptop, true, 7.85, DiskMediaType.Hdd);
        var hddEval = HardwareAdvisor.EvaluateTweaks(OptimizationMode.Laptop8Gb, hddProfile, TweakCatalog.All)
            .ToDictionary(e => e.Definition.Id);

        Assert.True(hddEval["disk_hdd_sysmain_manual"].IsRecommendedChecked);
        Assert.True(hddEval["disk_hdd_sysmain_manual"].IsApplicable);
        Assert.True(hddEval["disk_hdd_search_manual"].IsRecommendedChecked);
        Assert.True(hddEval["disk_hdd_search_manual"].IsApplicable);
        Assert.False(hddEval["disk_ssd_trim_ensure"].IsApplicable);
    }

    [Fact]
    public void EvaluateTweaks_LaptopNeverAutoDisablesHibernation_DesktopPerformanceDoes()
    {
        var laptop = MakeProfile(FormFactor.Laptop, true, 7.85, DiskMediaType.Ssd, hibernateEnabled: false);
        var laptopEval = HardwareAdvisor.EvaluateTweaks(OptimizationMode.DesktopPerformance, laptop, TweakCatalog.All)
            .ToDictionary(e => e.Definition.Id);

        Assert.False(laptopEval["pwr_disable_hibernation"].IsRecommendedChecked);
        Assert.Equal("warn.laptop_hibernate_keep", laptopEval["pwr_disable_hibernation"].WarningKey);
        Assert.True(laptopEval["pwr_keep_hibernation"].IsRecommendedChecked);
        Assert.False(laptopEval["pwr_desktop_high_perf"].IsRecommendedChecked);

        var desktop = MakeProfile(FormFactor.Desktop, false, 31.8, DiskMediaType.Ssd, hibernateEnabled: true);
        var desktopEval = HardwareAdvisor.EvaluateTweaks(OptimizationMode.DesktopPerformance, desktop, TweakCatalog.All)
            .ToDictionary(e => e.Definition.Id);

        Assert.True(desktopEval["pwr_disable_hibernation"].IsRecommendedChecked);
        Assert.True(desktopEval["pwr_desktop_high_perf"].IsRecommendedChecked);
        Assert.True(desktopEval["pwr_usb_no_suspend"].IsRecommendedChecked);
        Assert.True(desktopEval["pwr_desktop_timers"].IsRecommendedChecked);
        Assert.False(desktopEval["pwr_laptop_dual_mode"].IsApplicable);
    }

    [Fact]
    public void EvaluateTweaks_SafeModeOnlyChecksReversibleSafeItems()
    {
        var desktop16Gb = MakeProfile(FormFactor.Desktop, false, 15.8, DiskMediaType.Ssd);
        var eval = HardwareAdvisor.EvaluateTweaks(OptimizationMode.Safe, desktop16Gb, TweakCatalog.All);

        foreach (var item in eval.Where(e => e.IsRecommendedChecked))
        {
            Assert.True(item.Definition.Reversible, $"Non-reversible item checked in Safe mode: {item.Definition.Id}");
            Assert.Equal(TweakRisk.Safe, item.Definition.Risk);
        }

        Assert.False(eval.First(e => e.Definition.Id == "clean_temp_files").IsRecommendedChecked);
        Assert.False(eval.First(e => e.Definition.Id == "pwr_disable_hibernation").IsRecommendedChecked);
    }

    [Fact]
    public void GetRecommendedTrayDefaults_RespectsRamAndFormFactor()
    {
        var lowRamLaptop = MakeProfile(FormFactor.Laptop, true, 7.85, DiskMediaType.Ssd);
        var lowDefaults = HardwareAdvisor.GetRecommendedTrayDefaults(lowRamLaptop);
        Assert.True(lowDefaults.EnableThresholdAutoClean);
        Assert.True(lowDefaults.AutoSwitchLaptopPowerOnAcChange);

        var highRamDesktop = MakeProfile(FormFactor.Desktop, false, 31.8, DiskMediaType.Ssd);
        var highDefaults = HardwareAdvisor.GetRecommendedTrayDefaults(highRamDesktop);
        Assert.False(highDefaults.EnableThresholdAutoClean);
        Assert.False(highDefaults.EnableScheduledClean);
        Assert.False(highDefaults.AutoSwitchLaptopPowerOnAcChange);
    }

    [Fact]
    public void EvaluateTweaks_AppliesOsSpecificWinUtilTweaks()
    {
        var win11 = MakeProfile(FormFactor.Desktop, false, 16.0, DiskMediaType.Ssd, buildNumber: 22631);
        var win11Eval = HardwareAdvisor.EvaluateTweaks(OptimizationMode.DesktopPerformance, win11, TweakCatalog.All)
            .ToDictionary(e => e.Definition.Id);

        Assert.True(win11Eval["ux_win11_widgets_off"].IsApplicable);
        Assert.True(win11Eval["ux_win11_widgets_off"].IsRecommendedChecked);
        Assert.True(win11Eval["ux_win11_end_task"].IsApplicable);
        Assert.True(win11Eval["ux_win11_end_task"].IsRecommendedChecked);
        Assert.False(win11Eval["ux_win10_news_off"].IsApplicable);
        Assert.False(win11Eval["ux_win10_news_off"].IsRecommendedChecked);

        var win10 = MakeProfile(FormFactor.Laptop, true, 8.0, DiskMediaType.Ssd, buildNumber: 19045);
        var win10Eval = HardwareAdvisor.EvaluateTweaks(OptimizationMode.Laptop8Gb, win10, TweakCatalog.All)
            .ToDictionary(e => e.Definition.Id);

        Assert.False(win10Eval["ux_win11_widgets_off"].IsApplicable);
        Assert.False(win10Eval["ux_win11_widgets_off"].IsRecommendedChecked);
        Assert.False(win10Eval["ux_win11_end_task"].IsApplicable);
        Assert.False(win10Eval["ux_win11_end_task"].IsRecommendedChecked);
        Assert.True(win10Eval["ux_win10_news_off"].IsApplicable);
        Assert.True(win10Eval["ux_win10_news_off"].IsRecommendedChecked);
    }

    [Fact]
    public void EvaluateTweaks_MouseAccelOnlyAutoCheckedOnDesktop()
    {
        var desktop = MakeProfile(FormFactor.Desktop, false, 16.0, DiskMediaType.Ssd);
        var desktopEval = HardwareAdvisor.EvaluateTweaks(OptimizationMode.DesktopPerformance, desktop, TweakCatalog.All)
            .ToDictionary(e => e.Definition.Id);
        Assert.True(desktopEval["ux_disable_mouse_accel"].IsRecommendedChecked);

        var laptop = MakeProfile(FormFactor.Laptop, true, 8.0, DiskMediaType.Ssd);
        var laptopEval = HardwareAdvisor.EvaluateTweaks(OptimizationMode.DesktopPerformance, laptop, TweakCatalog.All)
            .ToDictionary(e => e.Definition.Id);
        Assert.False(laptopEval["ux_disable_mouse_accel"].IsRecommendedChecked);
    }

    [Fact]
    public void TweakCatalog_NeverTouchesPrintersSmartCardBluetoothAudioWifiOrSecurityServices()
    {
        var protectedServices = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Spooler",
            "PrintNotify",
            "PrintWorkflowUserSvc",
            "SCardSvr",
            "ScDeviceEnum",
            "bthserv",
            "BthAvctpSvc",
            "WbioSrvc",
            "Audiosrv",
            "AudioEndpointBuilder",
            "WlanSvc",
            "Dhcp",
            "Dnscache",
            "NlaSvc",
            "wuauserv",
            "WinDefend",
            "SecurityHealthService"
        };

        var touchedServices = TweakCatalog.All
            .SelectMany(t => t.Actions)
            .Where(a => a.Kind == TweakActionKind.ServiceStartup)
            .Select(a => a.ServiceName)
            .ToList();

        foreach (var svc in touchedServices)
        {
            Assert.DoesNotContain(svc, protectedServices);
        }
    }

    [Theory]
    [InlineData("NVIDIA GeForce RTX 4070 SUPER", true)]
    [InlineData("NVIDIA GeForce RTX 4060 Laptop GPU", true)]
    [InlineData("NVIDIA GeForce GTX 1660 Ti", true)]
    [InlineData("AMD Radeon RX 7800 XT", true)]
    [InlineData("Intel(R) Arc(TM) A770 Graphics", true)]
    [InlineData("Intel(R) UHD Graphics 770", false)]
    [InlineData("Intel(R) Iris(R) Xe Graphics", false)]
    [InlineData("AMD Radeon(TM) Graphics", false)]
    [InlineData("Microsoft Basic Display Adapter", false)]
    public void IsDiscreteGamingGpuName_ClassifiesCorrectly(string gpuName, bool expected)
    {
        Assert.Equal(expected, HardwareAdvisor.IsDiscreteGamingGpuName(gpuName));
    }

    [Fact]
    public void RecommendMode_AutoSelectsEsportsForDiscreteGamingGpuWith16GbOrMore()
    {
        var gamingDesktop = MakeProfile(FormFactor.Desktop, hasBattery: false, ramGb: 31.8, DiskMediaType.Ssd) with
        {
            Gpus = new[] { new GpuInfo { Name = "NVIDIA GeForce RTX 4070 SUPER", VramMb = 12288 } }
        };
        var gamingLaptop = MakeProfile(FormFactor.Laptop, hasBattery: true, ramGb: 15.8, DiskMediaType.Ssd) with
        {
            Gpus = new[]
            {
                new GpuInfo { Name = "Intel(R) UHD Graphics", VramMb = 128 },
                new GpuInfo { Name = "NVIDIA GeForce RTX 4060 Laptop GPU", VramMb = 8192 }
            }
        };
        var lowRamGamingLaptop = MakeProfile(FormFactor.Laptop, hasBattery: true, ramGb: 7.9, DiskMediaType.Ssd) with
        {
            Gpus = new[] { new GpuInfo { Name = "NVIDIA GeForce GTX 1650", VramMb = 4096 } }
        };
        var ultrabook = MakeProfile(FormFactor.Laptop, hasBattery: true, ramGb: 15.8, DiskMediaType.Ssd) with
        {
            Gpus = new[] { new GpuInfo { Name = "Intel(R) Iris(R) Xe Graphics", VramMb = 128 } }
        };

        Assert.Equal(OptimizationMode.EsportsGaming, HardwareAdvisor.RecommendMode(gamingDesktop));
        Assert.Equal(OptimizationMode.EsportsGaming, HardwareAdvisor.RecommendMode(gamingLaptop));
        Assert.Equal(OptimizationMode.Laptop8Gb, HardwareAdvisor.RecommendMode(lowRamGamingLaptop));
        Assert.Equal(OptimizationMode.Safe, HardwareAdvisor.RecommendMode(ultrabook));
        Assert.Equal("NVIDIA GeForce RTX 4060 Laptop GPU", HardwareAdvisor.GetPrimaryDiscreteGamingGpu(gamingLaptop)?.Name);
    }

    [Fact]
    public void GetAutoConfigSummaryKeys_ReflectsHardwareTraits()
    {
        var gamingLaptop = MakeProfile(FormFactor.Laptop, hasBattery: true, ramGb: 15.8, DiskMediaType.Ssd) with
        {
            Gpus = new[] { new GpuInfo { Name = "NVIDIA GeForce RTX 4060 Laptop GPU" } }
        };
        var summaryGaming = HardwareAdvisor.GetAutoConfigSummaryKeys(gamingLaptop, OptimizationMode.EsportsGaming);
        Assert.Contains("auto_summary.gpu_esports", summaryGaming);
        Assert.Contains("auto_summary.laptop_hibernate", summaryGaming);
        Assert.Contains("auto_summary.ssd_trim", summaryGaming);

        var oldDesktop = MakeProfile(FormFactor.Desktop, hasBattery: false, ramGb: 7.9, DiskMediaType.Hdd);
        var summaryOld = HardwareAdvisor.GetAutoConfigSummaryKeys(oldDesktop, OptimizationMode.DesktopPerformance);
        Assert.Contains("auto_summary.desktop_power", summaryOld);
        Assert.Contains("auto_summary.low_ram", summaryOld);
        Assert.Contains("auto_summary.hdd_io", summaryOld);
    }

    private static HardwareProfile MakeProfile(
        FormFactor formFactor,
        bool hasBattery,
        double ramGb,
        DiskMediaType diskType,
        bool trimEnabled = true,
        bool hibernateEnabled = true,
        int buildNumber = 22631) =>
        new()
        {
            Os = new OsInfo { Name = buildNumber >= 22000 ? "Windows 11" : "Windows 10", BuildNumber = buildNumber },
            Cpu = new CpuInfo
            {
                Name = "12th Gen Intel(R) Core(TM) i5-1240P",
                PhysicalCores = 12,
                LogicalProcessors = 16,
                ArchitectureClass = CpuArchitectureClass.IntelHybrid
            },
            Ram = new RamInfo { TotalGb = ramGb, AvailableGb = ramGb * 0.5, UsedPercent = 50, Tier = HardwareAdvisor.ClassifyRam(ramGb) },
            Disks = new[] { new DiskInfo { Model = "TestDisk", MediaType = diskType, IsSystemDisk = true, SizeGb = 512 } },
            Power = new PowerChassisInfo { FormFactor = formFactor, HasBattery = hasBattery, HibernateEnabled = hibernateEnabled, IsOnAcPower = true },
            TrimEnabled = trimEnabled
        };
}
