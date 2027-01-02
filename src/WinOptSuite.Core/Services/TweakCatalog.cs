using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Services;

public static class TweakCatalog
{
    private static readonly ISet<OptimizationMode> AllModes =
        new HashSet<OptimizationMode> { OptimizationMode.Laptop8Gb, OptimizationMode.DesktopPerformance, OptimizationMode.EsportsGaming, OptimizationMode.Safe };

    private static readonly ISet<OptimizationMode> LaptopAndDesktop =
        new HashSet<OptimizationMode> { OptimizationMode.Laptop8Gb, OptimizationMode.DesktopPerformance, OptimizationMode.EsportsGaming };

    private static readonly ISet<OptimizationMode> LaptopOnly =
        new HashSet<OptimizationMode> { OptimizationMode.Laptop8Gb };

    private static readonly ISet<OptimizationMode> DesktopOnly =
        new HashSet<OptimizationMode> { OptimizationMode.DesktopPerformance };

    private static readonly ISet<OptimizationMode> DesktopAndEsports =
        new HashSet<OptimizationMode> { OptimizationMode.DesktopPerformance, OptimizationMode.EsportsGaming };

    private static readonly ISet<OptimizationMode> EsportsOnly =
        new HashSet<OptimizationMode> { OptimizationMode.EsportsGaming };

    private static readonly ISet<OptimizationMode> NoDefaultMode =
        new HashSet<OptimizationMode>();

    public static IReadOnlyList<TweakDefinition> All { get; } = BuildCatalog();

    private static List<TweakDefinition> BuildCatalog() => new()
    {
        new TweakDefinition
        {
            Id = "bg_uwp_apps",
            TitleKey = "tweak.bg_uwp_apps.title",
            DescriptionKey = "tweak.bg_uwp_apps.desc",
            Category = TweakCategory.Background,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = false,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications",
                    "GlobalUserDisabled",
                    1),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\Search",
                    "BackgroundAppGlobalToggle",
                    0)
            }
        },
        new TweakDefinition
        {
            Id = "bg_startup_delay",
            TitleKey = "tweak.bg_startup_delay.title",
            DescriptionKey = "tweak.bg_startup_delay.desc",
            Category = TweakCategory.Background,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = false,
            DefaultModes = LaptopAndDesktop,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize",
                    "StartupDelayInMSec",
                    0)
            }
        },
        new TweakDefinition
        {
            Id = "bg_edge_prelaunch",
            TitleKey = "tweak.bg_edge_prelaunch.title",
            DescriptionKey = "tweak.bg_edge_prelaunch.desc",
            Category = TweakCategory.Background,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = LaptopAndDesktop,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Edge",
                    "StartupBoostEnabled",
                    0),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Edge",
                    "BackgroundModeEnabled",
                    0)
            }
        },
        new TweakDefinition
        {
            Id = "ux_menu_show_delay",
            TitleKey = "tweak.ux_menu_show_delay.title",
            DescriptionKey = "tweak.ux_menu_show_delay.desc",
            Category = TweakCategory.VisualUx,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = false,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegString(
                    RegistryHiveType.Hkcu,
                    @"Control Panel\Desktop",
                    "MenuShowDelay",
                    "0")
            }
        },
        new TweakDefinition
        {
            Id = "ux_window_animations",
            TitleKey = "tweak.ux_window_animations.title",
            DescriptionKey = "tweak.ux_window_animations.desc",
            Category = TweakCategory.VisualUx,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = false,
            DefaultModes = LaptopOnly,
            Actions = new[]
            {
                TweakActionSpec.SetRegString(
                    RegistryHiveType.Hkcu,
                    @"Control Panel\Desktop\WindowMetrics",
                    "MinAnimate",
                    "0"),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    "TaskbarAnimations",
                    0),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\DWM",
                    "EnableAeroPeek",
                    0)
            }
        },
        new TweakDefinition
        {
            Id = "ux_transparency",
            TitleKey = "tweak.ux_transparency.title",
            DescriptionKey = "tweak.ux_transparency.desc",
            Category = TweakCategory.VisualUx,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = false,
            DefaultModes = LaptopOnly,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "EnableTransparency",
                    0)
            }
        },
        new TweakDefinition
        {
            Id = "priv_telemetry",
            TitleKey = "tweak.priv_telemetry.title",
            DescriptionKey = "tweak.priv_telemetry.desc",
            Category = TweakCategory.PrivacyConsumer,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Windows\DataCollection",
                    "AllowTelemetry",
                    0)
            }
        },
        new TweakDefinition
        {
            Id = "priv_gamedvr",
            TitleKey = "tweak.priv_gamedvr.title",
            DescriptionKey = "tweak.priv_gamedvr.desc",
            Category = TweakCategory.PrivacyConsumer,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"System\GameConfigStore",
                    "GameDVR_Enabled",
                    0),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\GameDVR",
                    "AppCaptureEnabled",
                    0),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Windows\GameDVR",
                    "AllowGameDVR",
                    0)
            }
        },
        new TweakDefinition
        {
            Id = "priv_copilot",
            TitleKey = "tweak.priv_copilot.title",
            DescriptionKey = "tweak.priv_copilot.desc",
            Category = TweakCategory.PrivacyConsumer,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Policies\Microsoft\Windows\WindowsCopilot",
                    "TurnOffWindowsCopilot",
                    1),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot",
                    "TurnOffWindowsCopilot",
                    1)
            }
        },
        new TweakDefinition
        {
            Id = "priv_consumer_ads",
            TitleKey = "tweak.priv_consumer_ads.title",
            DescriptionKey = "tweak.priv_consumer_ads.desc",
            Category = TweakCategory.PrivacyConsumer,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Windows\CloudContent",
                    "DisableWindowsConsumerFeatures",
                    1),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Windows\CloudContent",
                    "DisableSoftLanding",
                    1),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo",
                    "Enabled",
                    0),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
                    "SubscribedContent-338388Enabled",
                    0),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
                    "SubscribedContent-338389Enabled",
                    0),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
                    "SubscribedContent-353694Enabled",
                    0),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
                    "SubscribedContent-353696Enabled",
                    0),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
                    "SystemPaneSuggestionsEnabled",
                    0),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager",
                    "SilentInstalledAppsEnabled",
                    0)
            }
        },
        new TweakDefinition
        {
            Id = "priv_bing_search",
            TitleKey = "tweak.priv_bing_search.title",
            DescriptionKey = "tweak.priv_bing_search.desc",
            Category = TweakCategory.PrivacyConsumer,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = false,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Policies\Microsoft\Windows\Explorer",
                    "DisableSearchBoxSuggestions",
                    1),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\Search",
                    "BingSearchEnabled",
                    0)
            }
        },
        new TweakDefinition
        {
            Id = "priv_activity_history",
            TitleKey = "tweak.priv_activity_history.title",
            DescriptionKey = "tweak.priv_activity_history.desc",
            Category = TweakCategory.PrivacyConsumer,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Windows\System",
                    "EnableActivityFeed",
                    0),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Windows\System",
                    "PublishUserActivities",
                    0),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Windows\System",
                    "UploadUserActivities",
                    0)
            }
        },
        new TweakDefinition
        {
            Id = "priv_feedback_diagnostics",
            TitleKey = "tweak.priv_feedback_diagnostics.title",
            DescriptionKey = "tweak.priv_feedback_diagnostics.desc",
            Category = TweakCategory.PrivacyConsumer,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"SOFTWARE\Microsoft\Siuf\Rules",
                    "NumberOfSIUFInPeriod",
                    0),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Windows\DataCollection",
                    "DoNotShowFeedbackNotifications",
                    1),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\Privacy",
                    "TailoredExperiencesWithDiagnosticDataEnabled",
                    0)
            }
        },
        new TweakDefinition
        {
            Id = "priv_delivery_opt_lan",
            TitleKey = "tweak.priv_delivery_opt_lan.title",
            DescriptionKey = "tweak.priv_delivery_opt_lan.desc",
            Category = TweakCategory.PrivacyConsumer,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization",
                    "DODownloadMode",
                    1)
            }
        },
        new TweakDefinition
        {
            Id = "priv_wifi_sense",
            TitleKey = "tweak.priv_wifi_sense.title",
            DescriptionKey = "tweak.priv_wifi_sense.desc",
            Category = TweakCategory.PrivacyConsumer,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"Software\Microsoft\PolicyManager\default\WiFi\AllowWiFiHotSpotReporting",
                    "Value",
                    0),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"Software\Microsoft\PolicyManager\default\WiFi\AllowAutoConnectToWiFiSenseHotspots",
                    "Value",
                    0)
            }
        },
        new TweakDefinition
        {
            Id = "bg_storage_sense",
            TitleKey = "tweak.bg_storage_sense.title",
            DescriptionKey = "tweak.bg_storage_sense.desc",
            Category = TweakCategory.Background,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = false,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy",
                    "01",
                    1)
            }
        },
        new TweakDefinition
        {
            Id = "ux_win11_widgets_off",
            TitleKey = "tweak.ux_win11_widgets_off.title",
            DescriptionKey = "tweak.ux_win11_widgets_off.desc",
            Category = TweakCategory.VisualUx,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Dsh",
                    "AllowNewsAndInterests",
                    0),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    "TaskbarDa",
                    0)
            }
        },
        new TweakDefinition
        {
            Id = "ux_win10_news_off",
            TitleKey = "tweak.ux_win10_news_off.title",
            DescriptionKey = "tweak.ux_win10_news_off.desc",
            Category = TweakCategory.VisualUx,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Windows\Windows Feeds",
                    "EnableFeeds",
                    0),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\Feeds",
                    "ShellFeedsTaskbarViewMode",
                    2)
            }
        },
        new TweakDefinition
        {
            Id = "ux_win11_end_task",
            TitleKey = "tweak.ux_win11_end_task.title",
            DescriptionKey = "tweak.ux_win11_end_task.desc",
            Category = TweakCategory.VisualUx,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = false,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarDeveloperSettings",
                    "TaskbarEndTask",
                    1)
            }
        },
        new TweakDefinition
        {
            Id = "ux_explorer_this_pc",
            TitleKey = "tweak.ux_explorer_this_pc.title",
            DescriptionKey = "tweak.ux_explorer_this_pc.desc",
            Category = TweakCategory.VisualUx,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = false,
            DefaultModes = LaptopAndDesktop,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    "LaunchTo",
                    1),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced",
                    "ShowSyncProviderNotifications",
                    0)
            }
        },
        new TweakDefinition
        {
            Id = "ux_disable_mouse_accel",
            TitleKey = "tweak.ux_disable_mouse_accel.title",
            DescriptionKey = "tweak.ux_disable_mouse_accel.desc",
            Category = TweakCategory.VisualUx,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = false,
            DefaultModes = DesktopAndEsports,
            Actions = new[]
            {
                TweakActionSpec.SetRegString(
                    RegistryHiveType.Hkcu,
                    @"Control Panel\Mouse",
                    "MouseSpeed",
                    "0"),
                TweakActionSpec.SetRegString(
                    RegistryHiveType.Hkcu,
                    @"Control Panel\Mouse",
                    "MouseThreshold1",
                    "0"),
                TweakActionSpec.SetRegString(
                    RegistryHiveType.Hkcu,
                    @"Control Panel\Mouse",
                    "MouseThreshold2",
                    "0")
            }
        },
        new TweakDefinition
        {
            Id = "svc_telemetry_manual",
            TitleKey = "tweak.svc_telemetry_manual.title",
            DescriptionKey = "tweak.svc_telemetry_manual.desc",
            Category = TweakCategory.Services,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetService("DiagTrack", ServiceStartupMode.Manual),
                TweakActionSpec.SetService("dmwappushservice", ServiceStartupMode.Manual)
            }
        },
        new TweakDefinition
        {
            Id = "svc_nonessential_manual",
            TitleKey = "tweak.svc_nonessential_manual.title",
            DescriptionKey = "tweak.svc_nonessential_manual.desc",
            Category = TweakCategory.Services,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = LaptopAndDesktop,
            Actions = new[]
            {
                TweakActionSpec.SetService("MapsBroker", ServiceStartupMode.Manual),
                TweakActionSpec.SetService("lfsvc", ServiceStartupMode.Manual),
                TweakActionSpec.SetService("RetailDemo", ServiceStartupMode.Manual),
                TweakActionSpec.SetService("WerSvc", ServiceStartupMode.Manual),
                TweakActionSpec.SetService("Fax", ServiceStartupMode.Manual),
                TweakActionSpec.SetService("RemoteRegistry", ServiceStartupMode.Manual)
            }
        },
        new TweakDefinition
        {
            Id = "svc_winutil_extra_manual",
            TitleKey = "tweak.svc_winutil_extra_manual.title",
            DescriptionKey = "tweak.svc_winutil_extra_manual.desc",
            Category = TweakCategory.Services,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = LaptopAndDesktop,
            Actions = new[]
            {
                TweakActionSpec.SetService("WMPNetworkSvc", ServiceStartupMode.Manual),
                TweakActionSpec.SetService("TrkWks", ServiceStartupMode.Manual),
                TweakActionSpec.SetService("wisvc", ServiceStartupMode.Manual),
                TweakActionSpec.SetService("SEMgrSvc", ServiceStartupMode.Manual),
                TweakActionSpec.SetService("WalletService", ServiceStartupMode.Manual),
                TweakActionSpec.SetService("AssignedAccessManagerSvc", ServiceStartupMode.Manual)
            }
        },
        new TweakDefinition
        {
            Id = "svc_xbox_manual",
            TitleKey = "tweak.svc_xbox_manual.title",
            DescriptionKey = "tweak.svc_xbox_manual.desc",
            Category = TweakCategory.Services,
            Risk = TweakRisk.Moderate,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = NoDefaultMode,
            Actions = new[]
            {
                TweakActionSpec.SetService("XblAuthManager", ServiceStartupMode.Manual),
                TweakActionSpec.SetService("XblGameSave", ServiceStartupMode.Manual),
                TweakActionSpec.SetService("XboxGipSvc", ServiceStartupMode.Manual),
                TweakActionSpec.SetService("XboxNetApiSvc", ServiceStartupMode.Manual)
            }
        },
        new TweakDefinition
        {
            Id = "disk_hdd_sysmain_manual",
            TitleKey = "tweak.disk_hdd_sysmain_manual.title",
            DescriptionKey = "tweak.disk_hdd_sysmain_manual.desc",
            Category = TweakCategory.Disk,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = NoDefaultMode,
            Actions = new[]
            {
                TweakActionSpec.SetService("SysMain", ServiceStartupMode.Manual)
            }
        },
        new TweakDefinition
        {
            Id = "disk_hdd_search_manual",
            TitleKey = "tweak.disk_hdd_search_manual.title",
            DescriptionKey = "tweak.disk_hdd_search_manual.desc",
            Category = TweakCategory.Disk,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = NoDefaultMode,
            Actions = new[]
            {
                TweakActionSpec.SetService("WSearch", ServiceStartupMode.Manual)
            }
        },
        new TweakDefinition
        {
            Id = "disk_ssd_trim_ensure",
            TitleKey = "tweak.disk_ssd_trim_ensure.title",
            DescriptionKey = "tweak.disk_ssd_trim_ensure.desc",
            Category = TweakCategory.Disk,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = NoDefaultMode,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SYSTEM\CurrentControlSet\Control\FileSystem",
                    "NtfsDisableDeleteNotify",
                    0)
            }
        },
        new TweakDefinition
        {
            Id = "disk_ntfs_no_last_access",
            TitleKey = "tweak.disk_ntfs_no_last_access.title",
            DescriptionKey = "tweak.disk_ntfs_no_last_access.desc",
            Category = TweakCategory.Disk,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SYSTEM\CurrentControlSet\Control\FileSystem",
                    "NtfsDisableLastAccessUpdate",
                    1)
            }
        },
        new TweakDefinition
        {
            Id = "ux_win11_classic_context_menu",
            TitleKey = "tweak.ux_win11_classic_context_menu.title",
            DescriptionKey = "tweak.ux_win11_classic_context_menu.desc",
            Category = TweakCategory.VisualUx,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = false,
            RequiresExplorerRestart = true,
            DefaultModes = LaptopAndDesktop,
            Actions = new[]
            {
                TweakActionSpec.CreateRegSubkeyWithDefault(
                    RegistryHiveType.Hkcu,
                    @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32",
                    "",
                    @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}")
            }
        },
        new TweakDefinition
        {
            Id = "wu_unthrottle_bandwidth",
            TitleKey = "tweak.wu_unthrottle_bandwidth.title",
            DescriptionKey = "tweak.wu_unthrottle_bandwidth.desc",
            Category = TweakCategory.Background,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization",
                    "DOMaxForegroundDownloadBandwidth",
                    0),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization",
                    "DOMaxBackgroundDownloadBandwidth",
                    0),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization",
                    "DOPercentageMaxForegroundBandwidth",
                    100),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization",
                    "DOPercentageMaxBackgroundBandwidth",
                    100)
            }
        },
        new TweakDefinition
        {
            Id = "wu_exclude_drivers",
            TitleKey = "tweak.wu_exclude_drivers.title",
            DescriptionKey = "tweak.wu_exclude_drivers.desc",
            Category = TweakCategory.Background,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = LaptopAndDesktop,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate",
                    "ExcludeWUDriversInQualityUpdate",
                    1)
            }
        },
        new TweakDefinition
        {
            Id = "pwr_laptop_dual_mode",
            TitleKey = "tweak.pwr_laptop_dual_mode.title",
            DescriptionKey = "tweak.pwr_laptop_dual_mode.desc",
            Category = TweakCategory.Power,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = LaptopOnly,
            Actions = new[]
            {
                TweakActionSpec.SetPower(PowerActionType.LaptopAcHighBatteryBalanced)
            }
        },
        new TweakDefinition
        {
            Id = "pwr_keep_hibernation",
            TitleKey = "tweak.pwr_keep_hibernation.title",
            DescriptionKey = "tweak.pwr_keep_hibernation.desc",
            Category = TweakCategory.Power,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = NoDefaultMode,
            Actions = new[]
            {
                TweakActionSpec.SetPower(PowerActionType.EnableHibernation)
            }
        },
        new TweakDefinition
        {
            Id = "pwr_laptop_force_hibernate_disable_sleep",
            TitleKey = "tweak.pwr_laptop_force_hibernate_disable_sleep.title",
            DescriptionKey = "tweak.pwr_laptop_force_hibernate_disable_sleep.desc",
            Category = TweakCategory.Power,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = NoDefaultMode,
            Actions = new[]
            {
                TweakActionSpec.SetPower(PowerActionType.LaptopForceHibernateDisableSleep)
            }
        },
        new TweakDefinition
        {
            Id = "pwr_desktop_high_perf",
            TitleKey = "tweak.pwr_desktop_high_perf.title",
            DescriptionKey = "tweak.pwr_desktop_high_perf.desc",
            Category = TweakCategory.Power,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = DesktopOnly,
            Actions = new[]
            {
                TweakActionSpec.SetPower(PowerActionType.DesktopHighPerformance)
            }
        },
        new TweakDefinition
        {
            Id = "pwr_desktop_ultimate_perf",
            TitleKey = "tweak.pwr_desktop_ultimate_perf.title",
            DescriptionKey = "tweak.pwr_desktop_ultimate_perf.desc",
            Category = TweakCategory.Power,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = NoDefaultMode,
            Actions = new[]
            {
                TweakActionSpec.SetPower(PowerActionType.DesktopUltimatePerformance)
            }
        },
        new TweakDefinition
        {
            Id = "pwr_desktop_no_power_throttling",
            TitleKey = "tweak.pwr_desktop_no_power_throttling.title",
            DescriptionKey = "tweak.pwr_desktop_no_power_throttling.desc",
            Category = TweakCategory.Power,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = DesktopOnly,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling",
                    "PowerThrottlingOff",
                    1)
            }
        },
        new TweakDefinition
        {
            Id = "pwr_disable_hibernation",
            TitleKey = "tweak.pwr_disable_hibernation.title",
            DescriptionKey = "tweak.pwr_disable_hibernation.desc",
            Category = TweakCategory.Power,
            Risk = TweakRisk.Moderate,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = DesktopOnly,
            Actions = new[]
            {
                TweakActionSpec.SetPower(PowerActionType.DisableHibernation)
            }
        },
        new TweakDefinition
        {
            Id = "pwr_usb_no_suspend",
            TitleKey = "tweak.pwr_usb_no_suspend.title",
            DescriptionKey = "tweak.pwr_usb_no_suspend.desc",
            Category = TweakCategory.Power,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = DesktopOnly,
            Actions = new[]
            {
                TweakActionSpec.SetPower(PowerActionType.DisableUsbSelectiveSuspend)
            }
        },
        new TweakDefinition
        {
            Id = "pwr_desktop_timers",
            TitleKey = "tweak.pwr_desktop_timers.title",
            DescriptionKey = "tweak.pwr_desktop_timers.desc",
            Category = TweakCategory.Power,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = DesktopOnly,
            Actions = new[]
            {
                TweakActionSpec.SetPower(PowerActionType.DesktopScreenAndSleepTimers)
            }
        },
        new TweakDefinition
        {
            Id = "game_mode_on",
            TitleKey = "tweak.game_mode_on.title",
            DescriptionKey = "tweak.game_mode_on.desc",
            Category = TweakCategory.GamingGpu,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = false,
            DefaultModes = DesktopAndEsports,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\GameBar",
                    "AutoGameModeEnabled",
                    1),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\GameBar",
                    "AllowAutoGameMode",
                    1)
            }
        },
        new TweakDefinition
        {
            Id = "gpu_hags_enable",
            TitleKey = "tweak.gpu_hags_enable.title",
            DescriptionKey = "tweak.gpu_hags_enable.desc",
            Category = TweakCategory.GamingGpu,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = EsportsOnly,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers",
                    "HwSchMode",
                    2)
            }
        },
        new TweakDefinition
        {
            Id = "gpu_windowed_optimizations",
            TitleKey = "tweak.gpu_windowed_optimizations.title",
            DescriptionKey = "tweak.gpu_windowed_optimizations.desc",
            Category = TweakCategory.GamingGpu,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = false,
            DefaultModes = DesktopAndEsports,
            Actions = new[]
            {
                TweakActionSpec.SetRegString(
                    RegistryHiveType.Hkcu,
                    @"Software\Microsoft\DirectX\UserGpuPreferences",
                    "DirectXUserGlobalSettings",
                    "SwapEffectUpgradeEnable=1;")
            }
        },
        new TweakDefinition
        {
            Id = "gpu_msi_mode",
            TitleKey = "tweak.gpu_msi_mode.title",
            DescriptionKey = "tweak.gpu_msi_mode.desc",
            Category = TweakCategory.GamingGpu,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = EsportsOnly,
            Actions = new[]
            {
                TweakActionSpec.SetPower(PowerActionType.EnableGpuMsiMode)
            }
        },
        new TweakDefinition
        {
            Id = "gpu_disable_mpo",
            TitleKey = "tweak.gpu_disable_mpo.title",
            DescriptionKey = "tweak.gpu_disable_mpo.desc",
            Category = TweakCategory.GamingGpu,
            Risk = TweakRisk.Moderate,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = NoDefaultMode,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Microsoft\Windows\Dwm",
                    "OverlayTestMode",
                    5)
            }
        },
        new TweakDefinition
        {
            Id = "game_mmcss_priority",
            TitleKey = "tweak.game_mmcss_priority.title",
            DescriptionKey = "tweak.game_mmcss_priority.desc",
            Category = TweakCategory.GamingGpu,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = EsportsOnly,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile",
                    "SystemResponsiveness",
                    10),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games",
                    "GPU Priority",
                    8),
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games",
                    "Priority",
                    6),
                TweakActionSpec.SetRegString(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games",
                    "Scheduling Category",
                    "High"),
                TweakActionSpec.SetRegString(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games",
                    "SFIO Priority",
                    "High")
            }
        },
        new TweakDefinition
        {
            Id = "pwr_disable_pcie_aspm",
            TitleKey = "tweak.pwr_disable_pcie_aspm.title",
            DescriptionKey = "tweak.pwr_disable_pcie_aspm.desc",
            Category = TweakCategory.GamingGpu,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = DesktopAndEsports,
            Actions = new[]
            {
                TweakActionSpec.SetPower(PowerActionType.DisablePcieAspm)
            }
        },
        new TweakDefinition
        {
            Id = "net_disable_throttling",
            TitleKey = "tweak.net_disable_throttling.title",
            DescriptionKey = "tweak.net_disable_throttling.desc",
            Category = TweakCategory.Network,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(
                    RegistryHiveType.Hklm,
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile",
                    "NetworkThrottlingIndex",
                    unchecked((int)0xFFFFFFFF))
            }
        },
        new TweakDefinition
        {
            Id = "net_tcp_autotuning",
            TitleKey = "tweak.net_tcp_autotuning.title",
            DescriptionKey = "tweak.net_tcp_autotuning.desc",
            Category = TweakCategory.Network,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetPower(PowerActionType.OptimizeTcpAutoTuning)
            }
        },
        new TweakDefinition
        {
            Id = "net_disable_nagle",
            TitleKey = "tweak.net_disable_nagle.title",
            DescriptionKey = "tweak.net_disable_nagle.desc",
            Category = TweakCategory.Network,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = EsportsOnly,
            Actions = new[]
            {
                TweakActionSpec.SetPower(PowerActionType.DisableNagleAlgorithm)
            }
        },
        new TweakDefinition
        {
            Id = "net_disable_nic_powersave",
            TitleKey = "tweak.net_disable_nic_powersave.title",
            DescriptionKey = "tweak.net_disable_nic_powersave.desc",
            Category = TweakCategory.Network,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = DesktopAndEsports,
            Actions = new[]
            {
                TweakActionSpec.SetPower(PowerActionType.DisableNicPowerSaving)
            }
        },
        new TweakDefinition
        {
            Id = "priv_win11_recall_off",
            TitleKey = "tweak.priv_win11_recall_off.title",
            DescriptionKey = "tweak.priv_win11_recall_off.desc",
            Category = TweakCategory.PrivacyConsumer,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(RegistryHiveType.Hkcu, @"Software\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1),
                TweakActionSpec.SetRegDWord(RegistryHiveType.Hklm, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1)
            }
        },
        new TweakDefinition
        {
            Id = "ux_show_file_extensions",
            TitleKey = "tweak.ux_show_file_extensions.title",
            DescriptionKey = "tweak.ux_show_file_extensions.desc",
            Category = TweakCategory.VisualUx,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = false,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(RegistryHiveType.Hkcu, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", 0)
            }
        },
        new TweakDefinition
        {
            Id = "ux_disable_lockscreen_ads",
            TitleKey = "tweak.ux_disable_lockscreen_ads.title",
            DescriptionKey = "tweak.ux_disable_lockscreen_ads.desc",
            Category = TweakCategory.PrivacyConsumer,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = false,
            DefaultModes = AllModes,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(RegistryHiveType.Hkcu, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "RotatingLockScreenOverlayEnabled", 0),
                TweakActionSpec.SetRegDWord(RegistryHiveType.Hkcu, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338387Enabled", 0)
            }
        },
        new TweakDefinition
        {
            Id = "ux_disable_aero_shake",
            TitleKey = "tweak.ux_disable_aero_shake.title",
            DescriptionKey = "tweak.ux_disable_aero_shake.desc",
            Category = TweakCategory.VisualUx,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = false,
            DefaultModes = NoDefaultMode,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(RegistryHiveType.Hkcu, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "DisallowShaking", 1)
            }
        },
        new TweakDefinition
        {
            Id = "wu_enterprise_security_policy",
            TitleKey = "tweak.wu_enterprise_security_policy.title",
            DescriptionKey = "tweak.wu_enterprise_security_policy.desc",
            Category = TweakCategory.Services,
            Risk = TweakRisk.Safe,
            Reversible = true,
            RequiresAdmin = true,
            DefaultModes = NoDefaultMode,
            Actions = new[]
            {
                TweakActionSpec.SetRegDWord(RegistryHiveType.Hklm, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "DeferFeatureUpdates", 1),
                TweakActionSpec.SetRegDWord(RegistryHiveType.Hklm, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "DeferFeatureUpdatesPeriodInDays", 365),
                TweakActionSpec.SetRegDWord(RegistryHiveType.Hklm, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "DeferQualityUpdates", 1),
                TweakActionSpec.SetRegDWord(RegistryHiveType.Hklm, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "DeferQualityUpdatesPeriodInDays", 4)
            }
        },
        new TweakDefinition
        {
            Id = "clean_temp_files",
            TitleKey = "tweak.clean_temp_files.title",
            DescriptionKey = "tweak.clean_temp_files.desc",
            Category = TweakCategory.Cleanup,
            Risk = TweakRisk.Safe,
            Reversible = false,
            RequiresAdmin = false,
            DefaultModes = LaptopAndDesktop,
            Actions = new[]
            {
                TweakActionSpec.CleanTemp()
            }
        }
    };
}
