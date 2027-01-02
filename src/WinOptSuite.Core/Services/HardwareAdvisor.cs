using System.Text.RegularExpressions;
using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Services;

public static partial class HardwareAdvisor
{
    public static CpuArchitectureClass ClassifyCpu(string name, int physicalCores, int logicalProcessors)
    {
        var normalized = name ?? "";

        bool isIntel = normalized.Contains("Intel", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("Core", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("Pentium", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("Celeron", StringComparison.OrdinalIgnoreCase);

        bool isAmd = normalized.Contains("AMD", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("Ryzen", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("EPYC", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("Threadripper", StringComparison.OrdinalIgnoreCase);

        bool isIntelHybridByName = IntelHybridGenRegex().IsMatch(normalized)
            || IntelCoreUltraRegex().IsMatch(normalized)
            || IntelSeries1Regex().IsMatch(normalized)
            || IntelNSeriesRegex().IsMatch(normalized);

        bool isAsymmetricTopology = physicalCores > 2
            && logicalProcessors > physicalCores
            && logicalProcessors != physicalCores * 2;

        if (isIntelHybridByName || (isIntel && isAsymmetricTopology))
        {
            return CpuArchitectureClass.IntelHybrid;
        }

        if (isAmd && physicalCores >= 4)
        {
            return CpuArchitectureClass.AmdMultiCore;
        }

        if (physicalCores > 0 && physicalCores <= 2)
        {
            return CpuArchitectureClass.LegacyDualCore;
        }

        return CpuArchitectureClass.StandardMultiCore;
    }

    public static RamTier ClassifyRam(double totalGb)
    {
        if (totalGb <= 8.5)
        {
            return RamTier.Low8GbOrLess;
        }

        if (totalGb >= 15.0)
        {
            return RamTier.High16GbOrMore;
        }

        return RamTier.Medium;
    }

    public static GpuInfo? GetPrimaryDiscreteGamingGpu(HardwareProfile profile)
    {
        if (profile.Gpus is null || profile.Gpus.Count == 0)
        {
            return null;
        }

        foreach (var gpu in profile.Gpus)
        {
            if (IsDiscreteGamingGpuName(gpu.Name))
            {
                return gpu;
            }
        }

        return null;
    }

    public static bool HasDiscreteGamingGpu(HardwareProfile profile) =>
        GetPrimaryDiscreteGamingGpu(profile) is not null;

    public static bool IsDiscreteGamingGpuName(string? gpuName)
    {
        if (string.IsNullOrWhiteSpace(gpuName))
        {
            return false;
        }

        if (IntegratedOrVirtualGpuRegex().IsMatch(gpuName))
        {
            return false;
        }

        return DiscreteGamingGpuRegex().IsMatch(gpuName);
    }

    public static OptimizationMode RecommendMode(HardwareProfile profile)
    {
        bool isLaptop = profile.Power.HasBattery || profile.Power.FormFactor == FormFactor.Laptop;
        bool hasGamingGpu = HasDiscreteGamingGpu(profile);

        if (hasGamingGpu && profile.Ram.Tier == RamTier.High16GbOrMore)
        {
            return OptimizationMode.EsportsGaming;
        }

        if (isLaptop)
        {
            return profile.Ram.Tier == RamTier.Low8GbOrLess
                ? OptimizationMode.Laptop8Gb
                : OptimizationMode.Safe;
        }

        return OptimizationMode.DesktopPerformance;
    }

    public static IReadOnlyList<string> GetAutoConfigSummaryKeys(HardwareProfile profile, OptimizationMode recommendedMode)
    {
        var keys = new List<string>(5);
        bool isLaptop = profile.Power.HasBattery || profile.Power.FormFactor == FormFactor.Laptop;

        if (recommendedMode == OptimizationMode.EsportsGaming)
        {
            keys.Add("auto_summary.gpu_esports");
        }

        if (isLaptop)
        {
            keys.Add("auto_summary.laptop_hibernate");
        }
        else
        {
            keys.Add("auto_summary.desktop_power");
        }

        if (profile.Ram.Tier == RamTier.Low8GbOrLess)
        {
            keys.Add("auto_summary.low_ram");
        }
        else if (profile.Ram.Tier == RamTier.High16GbOrMore && recommendedMode == OptimizationMode.Safe)
        {
            keys.Add("auto_summary.high_ram");
        }

        if (profile.PrimaryDiskType == DiskMediaType.Ssd)
        {
            keys.Add("auto_summary.ssd_trim");
        }
        else if (profile.PrimaryDiskType == DiskMediaType.Hdd)
        {
            keys.Add("auto_summary.hdd_io");
        }

        if (profile.Cpu.ArchitectureClass == CpuArchitectureClass.LegacyDualCore)
        {
            keys.Add("auto_summary.legacy_cpu");
        }

        return keys;
    }

    public static TraySettings GetRecommendedTrayDefaults(HardwareProfile profile)
    {
        bool isLaptop = profile.Power.HasBattery || profile.Power.FormFactor == FormFactor.Laptop;
        bool isLowRam = profile.Ram.Tier == RamTier.Low8GbOrLess;

        return new TraySettings
        {
            EnableThresholdAutoClean = isLowRam,
            ThresholdPercent = 80,
            EnableScheduledClean = false,
            ScheduledIntervalMinutes = 30,
            CooldownMinutes = 5,
            CleanStandbyList = false,
            StartWithWindowsHidden = false,
            MinimizeToTrayOnClose = true,
            AutoSwitchLaptopPowerOnAcChange = isLaptop
        };
    }

    public static IReadOnlyList<EvaluatedTweak> EvaluateTweaks(
        OptimizationMode mode,
        HardwareProfile profile,
        IReadOnlyList<TweakDefinition> catalog)
    {
        bool isLaptop = profile.Power.HasBattery || profile.Power.FormFactor == FormFactor.Laptop;
        bool isLowRam = profile.Ram.Tier == RamTier.Low8GbOrLess;
        bool isHighRam = profile.Ram.Tier == RamTier.High16GbOrMore;
        bool isLegacyCpu = profile.Cpu.ArchitectureClass == CpuArchitectureClass.LegacyDualCore;
        bool isAggressiveLowEnd = isLowRam || isLegacyCpu;
        var primaryDisk = profile.PrimaryDiskType;

        var results = new List<EvaluatedTweak>(catalog.Count);

        foreach (var tweak in catalog)
        {
            bool isChecked = tweak.DefaultModes.Contains(mode);
            bool isApplicable = true;
            string? reasonKey = null;
            string? warningKey = null;

            // Safe mode strict guardrail: only reversible, Safe-risk tweaks checked by default.
            if (mode == OptimizationMode.Safe && (!tweak.Reversible || tweak.Risk != TweakRisk.Safe))
            {
                isChecked = false;
                if (!tweak.Reversible)
                {
                    reasonKey = "reason.safe_mode_nonreversible";
                }
            }

            // Aggressive low-RAM or legacy dual-core overrides.
            if (isAggressiveLowEnd)
            {
                if (tweak.Id is "bg_uwp_apps" or "bg_startup_delay" or "bg_edge_prelaunch"
                    or "ux_menu_show_delay" or "ux_window_animations" or "ux_transparency"
                    or "svc_nonessential_manual" or "svc_winutil_extra_manual")
                {
                    isChecked = true;
                    reasonKey = isLegacyCpu ? "reason.legacy_cpu_aggressive" : "reason.low_ram_aggressive";
                }
            }

            // High-RAM (>=16GB) restraint: keep visual stripping off in Safe mode and avoid excessive changes.
            if (isHighRam && !isLegacyCpu && mode == OptimizationMode.Safe)
            {
                if (tweak.Id is "ux_window_animations" or "ux_transparency")
                {
                    isChecked = false;
                    reasonKey = "reason.high_ram_keep_visuals";
                }
            }

            // OS, Disk, and Form-Factor rules
            switch (tweak.Id)
            {
                case "ux_win11_widgets_off":
                case "ux_win11_end_task":
                case "ux_win11_classic_context_menu":
                case "priv_win11_recall_off":
                    if (!profile.Os.IsWindows11)
                    {
                        isChecked = false;
                        isApplicable = false;
                        reasonKey = "reason.win11_only";
                    }
                    break;

                case "ux_win10_news_off":
                    if (profile.Os.IsWindows11)
                    {
                        isChecked = false;
                        isApplicable = false;
                        reasonKey = "reason.win10_only";
                    }
                    break;

                case "ux_disable_mouse_accel":
                    if (isLaptop)
                    {
                        isChecked = false;
                        reasonKey = "reason.laptop_keep_touchpad_accel";
                    }
                    else if (mode == OptimizationMode.DesktopPerformance)
                    {
                        isChecked = true;
                        reasonKey = "reason.desktop_mouse_precision";
                    }
                    break;

                case "disk_hdd_sysmain_manual":
                case "disk_hdd_search_manual":
                    if (primaryDisk == DiskMediaType.Ssd)
                    {
                        isChecked = false;
                        isApplicable = false;
                        reasonKey = "reason.ssd_keep_index_sysmain";
                    }
                    else if (primaryDisk == DiskMediaType.Hdd)
                    {
                        isChecked = mode != OptimizationMode.Safe || tweak.Reversible;
                        isApplicable = true;
                        reasonKey = "reason.hdd_reduce_io";
                    }
                    else
                    {
                        isChecked = false;
                        reasonKey = "reason.disk_unknown";
                    }
                    break;

                case "disk_ssd_trim_ensure":
                    if (primaryDisk == DiskMediaType.Hdd)
                    {
                        isChecked = false;
                        isApplicable = false;
                        reasonKey = "reason.hdd_trim_na";
                    }
                    else if (primaryDisk == DiskMediaType.Ssd)
                    {
                        isApplicable = true;
                        isChecked = !profile.TrimEnabled;
                        reasonKey = profile.TrimEnabled ? "reason.ssd_trim_already_on" : "reason.ssd_trim_enable";
                    }
                    else
                    {
                        isChecked = false;
                        isApplicable = false;
                        reasonKey = "reason.disk_unknown";
                    }
                    break;

                // Laptop vs Desktop rules
                case "pwr_disable_hibernation":
                    if (isLaptop)
                    {
                        isChecked = false;
                        warningKey = "warn.laptop_hibernate_keep";
                        reasonKey = "reason.laptop_keep_hibernate";
                    }
                    else if (mode == OptimizationMode.DesktopPerformance)
                    {
                        isChecked = true;
                        reasonKey = "reason.desktop_disable_hibernate";
                    }
                    break;

                case "pwr_keep_hibernation":
                    if (isLaptop)
                    {
                        isApplicable = true;
                        isChecked = !profile.Power.HibernateEnabled;
                        reasonKey = profile.Power.HibernateEnabled
                            ? "reason.laptop_hibernate_already_on"
                            : "reason.laptop_restore_hibernate";
                    }
                    else
                    {
                        isApplicable = false;
                        isChecked = false;
                        reasonKey = "reason.desktop_hibernate_na";
                    }
                    break;

                case "pwr_laptop_dual_mode":
                    if (isLaptop)
                    {
                        isApplicable = true;
                        isChecked = mode is OptimizationMode.Laptop8Gb or OptimizationMode.EsportsGaming;
                        reasonKey = "reason.laptop_power_dual";
                    }
                    else
                    {
                        isApplicable = false;
                        isChecked = false;
                        reasonKey = "reason.desktop_laptop_power_na";
                    }
                    break;

                case "pwr_laptop_force_hibernate_disable_sleep":
                    if (isLaptop)
                    {
                        isApplicable = true;
                        isChecked = false;
                        reasonKey = "reason.laptop_force_hibernate_opt";
                    }
                    else
                    {
                        isApplicable = false;
                        isChecked = false;
                        reasonKey = "reason.desktop_laptop_power_na";
                    }
                    break;

                case "pwr_desktop_high_perf":
                case "pwr_desktop_no_power_throttling":
                case "pwr_usb_no_suspend":
                    if (isLaptop)
                    {
                        isChecked = tweak.Id == "pwr_usb_no_suspend" && mode == OptimizationMode.EsportsGaming;
                        reasonKey = isChecked ? null : "reason.laptop_skip_desktop_power";
                    }
                    else if (mode is OptimizationMode.DesktopPerformance or OptimizationMode.EsportsGaming)
                    {
                        isChecked = true;
                        reasonKey = "reason.desktop_power_opt";
                    }
                    break;

                case "pwr_desktop_timers":
                    if (isLaptop)
                    {
                        isChecked = false;
                        reasonKey = "reason.laptop_skip_desktop_power";
                    }
                    else if (mode == OptimizationMode.DesktopPerformance)
                    {
                        isChecked = true;
                        reasonKey = "reason.desktop_power_opt";
                    }
                    break;

                case "pwr_desktop_ultimate_perf":
                    if (isLaptop)
                    {
                        isApplicable = false;
                        isChecked = false;
                        reasonKey = "reason.laptop_skip_desktop_power";
                    }
                    break;
            }

            // Default UX note for MenuShowDelay / WindowAnimations
            if (reasonKey is null && tweak.Id == "ux_menu_show_delay")
            {
                reasonKey = "reason.ux_snappier_only";
            }

            results.Add(new EvaluatedTweak
            {
                Definition = tweak,
                IsRecommendedChecked = isChecked,
                IsApplicable = isApplicable,
                ReasonKey = reasonKey,
                WarningKey = warningKey
            });
        }

        return results;
    }

    public static string? GetCpuAdvisoryKey(CpuArchitectureClass cpuClass) => cpuClass switch
    {
        CpuArchitectureClass.IntelHybrid => "advisory.cpu_intel_hybrid",
        CpuArchitectureClass.AmdMultiCore => "advisory.cpu_amd_multicore",
        CpuArchitectureClass.LegacyDualCore => "advisory.cpu_legacy_dual",
        _ => null
    };

    private static readonly Regex _intelHybridGenRegex = new(@"i[3579]-1[234]\d{2,3}", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex _intelCoreUltraRegex = new(@"Core\s*(?:\(TM\)\s*)?Ultra", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex _intelSeries1Regex = new(@"Core\s*(?:\(TM\)\s*)?[357]\s+1\d{2}", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex _intelNSeriesRegex = new(@"\b(?:N95|N97|N100|N150|N200|N300|N305)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex _discreteGamingGpuRegex = new(@"(?:GeForce\s+(?:RTX|GTX)|NVIDIA\s+(?:RTX|GTX|TITAN)|\bRTX\s*\d{3,4}|\bGTX\s*(?:9|10|16)\d{2}|Radeon\s*(?:\(TM\)\s*)?RX\s*\d{3,4}|\bRX\s*(?:5\d{2}|6\d{3}|7\d{3}|9\d{3})|Intel\s*(?:\(R\)\s*)?Arc\s*(?:\(TM\)\s*)?[AB]\d{3})", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex _integratedOrVirtualGpuRegex = new(@"(?:Microsoft\s+Basic|VMware|VirtualBox|Hyper-V|Remote\s+Display|Parsec|Citrix|Intel\s*(?:\(R\)\s*)?(?:UHD|HD|Iris)|Radeon\s*\(TM\)\s*Graphics\b)", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static Regex IntelHybridGenRegex() => _intelHybridGenRegex;
    private static Regex IntelCoreUltraRegex() => _intelCoreUltraRegex;
    private static Regex IntelSeries1Regex() => _intelSeries1Regex;
    private static Regex IntelNSeriesRegex() => _intelNSeriesRegex;
    private static Regex DiscreteGamingGpuRegex() => _discreteGamingGpuRegex;
    private static Regex IntegratedOrVirtualGpuRegex() => _integratedOrVirtualGpuRegex;
}
