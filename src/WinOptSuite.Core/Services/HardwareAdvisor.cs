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

    public static OptimizationMode RecommendMode(HardwareProfile profile)
    {
        bool isLaptop = profile.Power.HasBattery || profile.Power.FormFactor == FormFactor.Laptop;

        if (isLaptop)
        {
            return profile.Ram.Tier == RamTier.Low8GbOrLess
                ? OptimizationMode.Laptop8Gb
                : OptimizationMode.Safe;
        }

        return OptimizationMode.DesktopPerformance;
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

    [GeneratedRegex(@"i[3579]-1[234]\d{2,3}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex IntelHybridGenRegex();

    [GeneratedRegex(@"Core\s*(?:\(TM\)\s*)?Ultra", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex IntelCoreUltraRegex();

    [GeneratedRegex(@"Core\s*(?:\(TM\)\s*)?[357]\s+1\d{2}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex IntelSeries1Regex();

    [GeneratedRegex(@"\b(?:N95|N97|N100|N150|N200|N300|N305)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex IntelNSeriesRegex();
}
