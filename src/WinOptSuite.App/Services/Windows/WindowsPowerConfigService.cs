using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;

namespace WinOptSuite.App.Services.Windows;

[SupportedOSPlatform("windows")]
public sealed partial class WindowsPowerConfigService : IPowerConfigService
{
    private const string HighPerformanceGuid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    private const string UltimatePerformanceGuid = "e9a42b02-d5df-448d-aa00-03f14749eb61";
    private const string BalancedGuid = "381b4222-f694-41f0-9685-ff5bb260df2e";
    private const string OverlayBetterPerformanceGuid = "00000000-0000-0000-0000-000000000000";
    private const string OverlayBestPerformanceGuid = "ded574b5-45a0-4f42-8737-46345c09c238";

    private const string SubUsb = "2a737441-1930-4402-8d77-b2bebba308a3";
    private const string UsbSelectiveSuspend = "48e6b7a6-50f5-4782-a5d4-53bb8f07e226";

    private const string SubVideo = "7516b95f-f776-4464-8c53-06167f40cc99";
    private const string VideoIdle = "3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e";

    private const string SubSleep = "238c9fa8-0aad-41ed-83f4-97be242c8f20";
    private const string StandbyIdle = "29f6c1db-86da-48c5-9fdb-f2b67b1f44da";

    private const string SubProcessor = "54533251-82be-4824-96c1-47b60b740d00";
    private const string ProcMaxState = "bc5038f7-23e0-4960-96da-33abaf5935ec";

    private const string SubPciExpress = "501a4d13-42af-4429-9fd1-a8218c268e20";
    private const string PcieAspm = "ee12f906-d277-404b-b6da-e5fa1a576df5";

    private const string DisplayClassKeyPath = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
    private const string NicClassKeyPath = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}";
    private const string TcpInterfacesKeyPath = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces";

    [DllImport("powrprof.dll", EntryPoint = "PowerSetActiveOverlayScheme")]
    private static extern uint PowerSetActiveOverlayScheme(ref Guid OverlaySchemeGuid);

    public async Task<ActionSnapshot> CaptureSnapshotAsync(PowerActionType actionType, CancellationToken cancellationToken = default)
    {
        var snap = new ActionSnapshot
        {
            Kind = TweakActionKind.PowerConfig,
            PowerAction = actionType,
            PreviousPowerSchemeGuid = await GetActiveSchemeGuidAsync(cancellationToken),
            PreviousHibernateEnabled = await IsHibernateEnabledAsync(cancellationToken)
        };

        switch (actionType)
        {
            case PowerActionType.DisableUsbSelectiveSuspend:
            {
                var (ac, dc) = await QueryAcDcSettingAsync(SubUsb, UsbSelectiveSuspend, cancellationToken);
                snap.PreviousUsbSuspendAc = ac;
                snap.PreviousUsbSuspendDc = dc;
                break;
            }
            case PowerActionType.DesktopScreenAndSleepTimers:
            {
                var (monAc, _) = await QueryAcDcSettingAsync(SubVideo, VideoIdle, cancellationToken);
                var (slpAc, _) = await QueryAcDcSettingAsync(SubSleep, StandbyIdle, cancellationToken);
                snap.PreviousMonitorTimeoutAc = monAc;
                snap.PreviousStandbyTimeoutAc = slpAc;
                break;
            }
            case PowerActionType.LaptopAcHighBatteryBalanced:
            {
                var (cpuAc, cpuDc) = await QueryAcDcSettingAsync(SubProcessor, ProcMaxState, cancellationToken);
                snap.PreviousCpuAcMaxState = cpuAc;
                snap.PreviousCpuDcMaxState = cpuDc;
                break;
            }
            case PowerActionType.DisablePcieAspm:
            {
                var (ac, _) = await QueryAcDcSettingAsync(SubPciExpress, PcieAspm, cancellationToken);
                snap.ExtraStateJson = JsonSerializer.Serialize(new Dictionary<string, int?> { ["ac"] = ac });
                break;
            }
            case PowerActionType.EnableGpuMsiMode:
            {
                var prev = CaptureGpuMsiSnapshot();
                snap.ExtraStateJson = JsonSerializer.Serialize(prev);
                break;
            }
            case PowerActionType.OptimizeTcpAutoTuning:
            {
                var res = await HiddenProcessRunner.RunAsync("netsh", "int tcp show global", cancellationToken: cancellationToken);
                var m = Regex.Match(res.StdOut, @"Receive Window Auto-Tuning Level\s*:\s*(\S+)", RegexOptions.IgnoreCase);
                string prevLevel = m.Success ? m.Groups[1].Value.Trim() : "normal";
                snap.ExtraStateJson = JsonSerializer.Serialize(new Dictionary<string, string> { ["level"] = prevLevel });
                break;
            }
            case PowerActionType.DisableNagleAlgorithm:
            {
                var prev = CaptureNagleSnapshot();
                snap.ExtraStateJson = JsonSerializer.Serialize(prev);
                break;
            }
            case PowerActionType.DisableNicPowerSaving:
            {
                var prev = CaptureNicPowerSnapshot();
                snap.ExtraStateJson = JsonSerializer.Serialize(prev);
                break;
            }
            case PowerActionType.LaptopForceHibernateDisableSleep:
            {
                var prev = await CaptureForceHibernateSnapshotAsync(cancellationToken);
                snap.ExtraStateJson = JsonSerializer.Serialize(prev);
                break;
            }
        }

        return snap;
    }

    public async Task<string> ApplyAsync(PowerActionType actionType, AppSettings settings, CancellationToken cancellationToken = default)
    {
        switch (actionType)
        {
            case PowerActionType.DesktopHighPerformance:
            {
                bool activated = await TryActivateSchemeOrOverlayAsync(HighPerformanceGuid, OverlayBestPerformanceGuid, cancellationToken);
                return activated ? "PowerPlan=HighPerformance" : "PowerPlan=BestPerformanceOverlay";
            }

            case PowerActionType.DesktopUltimatePerformance:
            {
                bool activated = await TryActivateSchemeOrOverlayAsync(UltimatePerformanceGuid, OverlayBestPerformanceGuid, cancellationToken);
                return activated ? "PowerPlan=UltimatePerformance" : "PowerPlan=BestPerformanceOverlay";
            }

            case PowerActionType.LaptopAcHighBatteryBalanced:
            {
                // Always keep hibernation enabled on laptops and avoid touching core parking.
                await HiddenProcessRunner.RunAsync("powercfg", "/h on", cancellationToken: cancellationToken);
                await HiddenProcessRunner.RunAsync("powercfg", $"/setacvalueindex SCHEME_CURRENT {SubProcessor} {ProcMaxState} 100", cancellationToken: cancellationToken);
                await HiddenProcessRunner.RunAsync("powercfg", $"/setdcvalueindex SCHEME_CURRENT {SubProcessor} {ProcMaxState} 99", cancellationToken: cancellationToken);
                await HiddenProcessRunner.RunAsync("powercfg", "/setactive SCHEME_CURRENT", cancellationToken: cancellationToken);

                bool onAc = new WindowsHardwareDetector().IsOnAcPower();
                await ApplyLaptopPowerModeAsync(onAc, cancellationToken);
                return "LaptopPower=AC:High/DC:Balanced (Hibernate preserved)";
            }

            case PowerActionType.DisableHibernation:
            {
                var res = await HiddenProcessRunner.RunAsync("powercfg", "/h off", cancellationToken: cancellationToken);
                if (res.ExitCode != 0)
                {
                    throw new InvalidOperationException($"powercfg /h off failed: {res.StdErr} {res.StdOut}".Trim());
                }
                return "Hibernate=Off";
            }

            case PowerActionType.EnableHibernation:
            {
                var res = await HiddenProcessRunner.RunAsync("powercfg", "/h on", cancellationToken: cancellationToken);
                if (res.ExitCode != 0)
                {
                    throw new InvalidOperationException($"powercfg /h on failed: {res.StdErr} {res.StdOut}".Trim());
                }
                return "Hibernate=On";
            }

            case PowerActionType.DisableUsbSelectiveSuspend:
            {
                await HiddenProcessRunner.RunAsync("powercfg", $"/setacvalueindex SCHEME_CURRENT {SubUsb} {UsbSelectiveSuspend} 0", cancellationToken: cancellationToken);
                await HiddenProcessRunner.RunAsync("powercfg", $"/setdcvalueindex SCHEME_CURRENT {SubUsb} {UsbSelectiveSuspend} 0", cancellationToken: cancellationToken);
                await HiddenProcessRunner.RunAsync("powercfg", "/setactive SCHEME_CURRENT", cancellationToken: cancellationToken);
                return "UsbSelectiveSuspend=Disabled";
            }

            case PowerActionType.DesktopScreenAndSleepTimers:
            {
                int monMin = WinOptSuite.Core.CompatMath.Clamp(settings.DesktopMonitorTimeoutMinutes, 0, 1440);
                int slpMin = WinOptSuite.Core.CompatMath.Clamp(settings.DesktopSleepTimeoutMinutes, 0, 1440);
                await HiddenProcessRunner.RunAsync("powercfg", $"/change monitor-timeout-ac {monMin}", cancellationToken: cancellationToken);
                await HiddenProcessRunner.RunAsync("powercfg", $"/change standby-timeout-ac {slpMin}", cancellationToken: cancellationToken);
                return $"AC Monitor={monMin}m, Sleep={slpMin}m";
            }

            case PowerActionType.DisablePcieAspm:
            {
                await HiddenProcessRunner.RunAsync("powercfg", $"/setacvalueindex SCHEME_CURRENT {SubPciExpress} {PcieAspm} 0", cancellationToken: cancellationToken);
                await HiddenProcessRunner.RunAsync("powercfg", "/setactive SCHEME_CURRENT", cancellationToken: cancellationToken);
                return "PCIe ASPM (AC)=Off";
            }

            case PowerActionType.EnableGpuMsiMode:
            {
                int count = ApplyGpuMsiMode();
                return $"GPU MSI Mode enabled on {count} PCIe GPU(s) (reboot to take full effect)";
            }

            case PowerActionType.OptimizeTcpAutoTuning:
            {
                await HiddenProcessRunner.RunAsync("netsh", "int tcp set global autotuninglevel=normal", cancellationToken: cancellationToken);
                return "TCP Receive Window Auto-Tuning=normal";
            }

            case PowerActionType.DisableNagleAlgorithm:
            {
                int count = ApplyDisableNagle();
                return $"Nagle disabled (TcpAckFrequency=1, TCPNoDelay=1) on {count} active NIC(s)";
            }

            case PowerActionType.DisableNicPowerSaving:
            {
                int count = ApplyDisableNicPowerSaving();
                return $"NIC Power Saving disabled on {count} adapter(s)";
            }

            case PowerActionType.LaptopForceHibernateDisableSleep:
            {
                await ApplyForceHibernateDisableSleepAsync(cancellationToken);
                return "Laptop forced to Hibernate (Lid/Power/Sleep buttons & idle -> Hibernate; Sleep timeout=0 & hidden in Start Menu)";
            }

            default:
                return actionType.ToString();
        }
    }

    public async Task RestoreAsync(ActionSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        switch (snapshot.PowerAction)
        {
            case PowerActionType.DesktopHighPerformance:
            case PowerActionType.DesktopUltimatePerformance:
                if (!string.IsNullOrWhiteSpace(snapshot.PreviousPowerSchemeGuid))
                {
                    await HiddenProcessRunner.RunAsync("powercfg", $"/setactive {snapshot.PreviousPowerSchemeGuid}", cancellationToken: cancellationToken);
                }
                TrySetOverlay(OverlayBetterPerformanceGuid);
                break;

            case PowerActionType.DisableHibernation:
            case PowerActionType.EnableHibernation:
                if (snapshot.PreviousHibernateEnabled.HasValue)
                {
                    string flag = snapshot.PreviousHibernateEnabled.Value ? "on" : "off";
                    await HiddenProcessRunner.RunAsync("powercfg", $"/h {flag}", cancellationToken: cancellationToken);
                }
                break;

            case PowerActionType.DisableUsbSelectiveSuspend:
                if (snapshot.PreviousUsbSuspendAc.HasValue)
                {
                    await HiddenProcessRunner.RunAsync("powercfg", $"/setacvalueindex SCHEME_CURRENT {SubUsb} {UsbSelectiveSuspend} {snapshot.PreviousUsbSuspendAc.Value}", cancellationToken: cancellationToken);
                }
                if (snapshot.PreviousUsbSuspendDc.HasValue)
                {
                    await HiddenProcessRunner.RunAsync("powercfg", $"/setdcvalueindex SCHEME_CURRENT {SubUsb} {UsbSelectiveSuspend} {snapshot.PreviousUsbSuspendDc.Value}", cancellationToken: cancellationToken);
                }
                await HiddenProcessRunner.RunAsync("powercfg", "/setactive SCHEME_CURRENT", cancellationToken: cancellationToken);
                break;

            case PowerActionType.DesktopScreenAndSleepTimers:
                if (snapshot.PreviousMonitorTimeoutAc.HasValue)
                {
                    await HiddenProcessRunner.RunAsync("powercfg", $"/setacvalueindex SCHEME_CURRENT {SubVideo} {VideoIdle} {snapshot.PreviousMonitorTimeoutAc.Value}", cancellationToken: cancellationToken);
                }
                if (snapshot.PreviousStandbyTimeoutAc.HasValue)
                {
                    await HiddenProcessRunner.RunAsync("powercfg", $"/setacvalueindex SCHEME_CURRENT {SubSleep} {StandbyIdle} {snapshot.PreviousStandbyTimeoutAc.Value}", cancellationToken: cancellationToken);
                }
                await HiddenProcessRunner.RunAsync("powercfg", "/setactive SCHEME_CURRENT", cancellationToken: cancellationToken);
                break;

            case PowerActionType.LaptopAcHighBatteryBalanced:
                if (snapshot.PreviousCpuAcMaxState.HasValue)
                {
                    await HiddenProcessRunner.RunAsync("powercfg", $"/setacvalueindex SCHEME_CURRENT {SubProcessor} {ProcMaxState} {snapshot.PreviousCpuAcMaxState.Value}", cancellationToken: cancellationToken);
                }
                if (snapshot.PreviousCpuDcMaxState.HasValue)
                {
                    await HiddenProcessRunner.RunAsync("powercfg", $"/setdcvalueindex SCHEME_CURRENT {SubProcessor} {ProcMaxState} {snapshot.PreviousCpuDcMaxState.Value}", cancellationToken: cancellationToken);
                }
                if (!string.IsNullOrWhiteSpace(snapshot.PreviousPowerSchemeGuid))
                {
                    await HiddenProcessRunner.RunAsync("powercfg", $"/setactive {snapshot.PreviousPowerSchemeGuid}", cancellationToken: cancellationToken);
                }
                TrySetOverlay(OverlayBetterPerformanceGuid);
                break;

            case PowerActionType.DisablePcieAspm:
                if (!string.IsNullOrWhiteSpace(snapshot.ExtraStateJson))
                {
                    var dict = JsonSerializer.Deserialize<Dictionary<string, int?>>(snapshot.ExtraStateJson!);
                    if (dict is not null && dict.TryGetValue("ac", out var prevAc) && prevAc.HasValue)
                    {
                        await HiddenProcessRunner.RunAsync("powercfg", $"/setacvalueindex SCHEME_CURRENT {SubPciExpress} {PcieAspm} {prevAc.Value}", cancellationToken: cancellationToken);
                        await HiddenProcessRunner.RunAsync("powercfg", "/setactive SCHEME_CURRENT", cancellationToken: cancellationToken);
                    }
                }
                break;

            case PowerActionType.EnableGpuMsiMode:
                RestoreRegistryDWordMap(snapshot.ExtraStateJson, "MSISupported");
                break;

            case PowerActionType.OptimizeTcpAutoTuning:
                if (!string.IsNullOrWhiteSpace(snapshot.ExtraStateJson))
                {
                    var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(snapshot.ExtraStateJson!);
                    string level = dict is not null && dict.TryGetValue("level", out var lv) && !string.IsNullOrWhiteSpace(lv) ? lv : "normal";
                    await HiddenProcessRunner.RunAsync("netsh", $"int tcp set global autotuninglevel={level}", cancellationToken: cancellationToken);
                }
                break;

            case PowerActionType.DisableNagleAlgorithm:
                RestoreNagleSnapshot(snapshot.ExtraStateJson);
                break;

            case PowerActionType.DisableNicPowerSaving:
                RestoreRegistryDWordMap(snapshot.ExtraStateJson, "PnPCapabilities");
                break;

            case PowerActionType.LaptopForceHibernateDisableSleep:
                await RestoreForceHibernateSnapshotAsync(snapshot.ExtraStateJson, cancellationToken);
                break;
        }
    }

    private const string SubButtons = "4f971e89-eebd-4455-a8de-9e59040e7347";
    private const string LidAction = "5ca83367-6e45-459f-a27b-476b1d01c936";
    private const string PowerButtonAction = "7648efa3-dd9c-4e3e-b566-50f929386280";
    private const string SleepButtonAction = "96996bc0-ad50-47ec-923b-6f41874dd9eb";
    private const string HibernateIdle = "9d7815a6-7ee4-497e-8888-515a05f02364";
    private const string FlyoutKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FlyoutMenuSettings";

    private async Task<Dictionary<string, int?>> CaptureForceHibernateSnapshotAsync(CancellationToken ct)
    {
        var map = new Dictionary<string, int?>();
        var (sleepAc, sleepDc) = await QueryPowerSettingAsync(SubSleep, StandbyIdle, ct);
        var (hibAc, hibDc) = await QueryPowerSettingAsync(SubSleep, HibernateIdle, ct);
        var (lidAc, lidDc) = await QueryPowerSettingAsync(SubButtons, LidAction, ct);
        var (pwrAc, pwrDc) = await QueryPowerSettingAsync(SubButtons, PowerButtonAction, ct);
        var (slpBtnAc, slpBtnDc) = await QueryPowerSettingAsync(SubButtons, SleepButtonAction, ct);

        map["sleepAc"] = sleepAc; map["sleepDc"] = sleepDc;
        map["hibAc"] = hibAc; map["hibDc"] = hibDc;
        map["lidAc"] = lidAc; map["lidDc"] = lidDc;
        map["pwrAc"] = pwrAc; map["pwrDc"] = pwrDc;
        map["slpBtnAc"] = slpBtnAc; map["slpBtnDc"] = slpBtnDc;

        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(FlyoutKeyPath, writable: false);
            map["showSleep"] = k?.GetValue("ShowSleepOption") is int s ? s : null;
            map["showHib"] = k?.GetValue("ShowHibernateOption") is int h ? h : null;
        }
        catch { }

        return map;
    }

    private static async Task ApplyForceHibernateDisableSleepAsync(CancellationToken ct)
    {
        await HiddenProcessRunner.RunAsync("powercfg", "/hibernate on", cancellationToken: ct);
        await HiddenProcessRunner.RunAsync("powercfg", "/change standby-timeout-ac 0", cancellationToken: ct);
        await HiddenProcessRunner.RunAsync("powercfg", "/change standby-timeout-dc 0", cancellationToken: ct);
        await HiddenProcessRunner.RunAsync("powercfg", "/change hibernate-timeout-ac 30", cancellationToken: ct);
        await HiddenProcessRunner.RunAsync("powercfg", "/change hibernate-timeout-dc 15", cancellationToken: ct);

        // Action value 2 = Hibernate (0=Do nothing, 1=Sleep, 2=Hibernate, 3=Shut down)
        await HiddenProcessRunner.RunAsync("powercfg", $"/setacvalueindex SCHEME_CURRENT {SubButtons} {LidAction} 2", cancellationToken: ct);
        await HiddenProcessRunner.RunAsync("powercfg", $"/setdcvalueindex SCHEME_CURRENT {SubButtons} {LidAction} 2", cancellationToken: ct);
        await HiddenProcessRunner.RunAsync("powercfg", $"/setacvalueindex SCHEME_CURRENT {SubButtons} {PowerButtonAction} 2", cancellationToken: ct);
        await HiddenProcessRunner.RunAsync("powercfg", $"/setdcvalueindex SCHEME_CURRENT {SubButtons} {PowerButtonAction} 2", cancellationToken: ct);
        await HiddenProcessRunner.RunAsync("powercfg", $"/setacvalueindex SCHEME_CURRENT {SubButtons} {SleepButtonAction} 2", cancellationToken: ct);
        await HiddenProcessRunner.RunAsync("powercfg", $"/setdcvalueindex SCHEME_CURRENT {SubButtons} {SleepButtonAction} 2", cancellationToken: ct);
        await HiddenProcessRunner.RunAsync("powercfg", "/setactive SCHEME_CURRENT", cancellationToken: ct);

        try
        {
            using var k = Registry.LocalMachine.CreateSubKey(FlyoutKeyPath, writable: true);
            k?.SetValue("ShowSleepOption", 0, RegistryValueKind.DWord);
            k?.SetValue("ShowHibernateOption", 1, RegistryValueKind.DWord);
        }
        catch { }
    }

    private static async Task RestoreForceHibernateSnapshotAsync(string? json, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(json)) return;
        try
        {
            var map = JsonSerializer.Deserialize<Dictionary<string, int?>>(json!);
            if (map is null) return;

            async Task RestorePair(string sub, string setting, string acKey, string dcKey)
            {
                if (map.TryGetValue(acKey, out var ac) && ac.HasValue)
                    await HiddenProcessRunner.RunAsync("powercfg", $"/setacvalueindex SCHEME_CURRENT {sub} {setting} {ac.Value}", cancellationToken: ct);
                if (map.TryGetValue(dcKey, out var dc) && dc.HasValue)
                    await HiddenProcessRunner.RunAsync("powercfg", $"/setdcvalueindex SCHEME_CURRENT {sub} {setting} {dc.Value}", cancellationToken: ct);
            }

            await RestorePair(SubSleep, StandbyIdle, "sleepAc", "sleepDc");
            await RestorePair(SubSleep, HibernateIdle, "hibAc", "hibDc");
            await RestorePair(SubButtons, LidAction, "lidAc", "lidDc");
            await RestorePair(SubButtons, PowerButtonAction, "pwrAc", "pwrDc");
            await RestorePair(SubButtons, SleepButtonAction, "slpBtnAc", "slpBtnDc");
            await HiddenProcessRunner.RunAsync("powercfg", "/setactive SCHEME_CURRENT", cancellationToken: ct);

            using var k = Registry.LocalMachine.OpenSubKey(FlyoutKeyPath, writable: true);
            if (k is not null)
            {
                if (map.TryGetValue("showSleep", out var s) && s.HasValue) k.SetValue("ShowSleepOption", s.Value, RegistryValueKind.DWord);
                else k.DeleteValue("ShowSleepOption", throwOnMissingValue: false);

                if (map.TryGetValue("showHib", out var h) && h.HasValue) k.SetValue("ShowHibernateOption", h.Value, RegistryValueKind.DWord);
                else k.DeleteValue("ShowHibernateOption", throwOnMissingValue: false);
            }
        }
        catch { }
    }

    private static List<string> EnumeratePciGpuMsiKeyPaths()
    {
        var paths = new List<string>();
        try
        {
            using var pciRoot = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\PCI");
            if (pciRoot is null) return paths;

            foreach (var devId in pciRoot.GetSubKeyNames())
            {
                // NVIDIA (10DE), AMD (1002), Intel (8086)
                if (!devId.Contains("VEN_10DE", StringComparison.OrdinalIgnoreCase) &&
                    !devId.Contains("VEN_1002", StringComparison.OrdinalIgnoreCase) &&
                    !devId.Contains("VEN_8086", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                using var devKey = pciRoot.OpenSubKey(devId);
                if (devKey is null) continue;

                foreach (var inst in devKey.GetSubKeyNames())
                {
                    using var instKey = devKey.OpenSubKey(inst);
                    if (instKey is null) continue;

                    string? cls = instKey.GetValue("Class") as string;
                    if (!string.Equals(cls, "Display", StringComparison.OrdinalIgnoreCase)) continue;

                    string msiPath = $@"SYSTEM\CurrentControlSet\Enum\PCI\{devId}\{inst}\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties";
                    paths.Add(msiPath);
                }
            }
        }
        catch
        {
            // Ignore enumeration errors.
        }
        return paths;
    }

    private static Dictionary<string, int?> CaptureGpuMsiSnapshot()
    {
        var snap = new Dictionary<string, int?>();
        foreach (var path in EnumeratePciGpuMsiKeyPaths())
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(path);
                object? val = key?.GetValue("MSISupported");
                snap[path] = val is int iv ? iv : null;
            }
            catch
            {
                // Skip unreadable device key.
            }
        }
        return snap;
    }

    private static int ApplyGpuMsiMode()
    {
        int count = 0;
        foreach (var path in EnumeratePciGpuMsiKeyPaths())
        {
            try
            {
                using var key = Registry.LocalMachine.CreateSubKey(path, writable: true);
                if (key is not null)
                {
                    key.SetValue("MSISupported", 1, RegistryValueKind.DWord);
                    count++;
                }
            }
            catch
            {
                // Skip locked device key.
            }
        }
        return count;
    }

    private static List<string> EnumerateActiveTcpInterfacePaths()
    {
        var paths = new List<string>();
        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(TcpInterfacesKeyPath);
            if (root is null) return paths;

            foreach (var guid in root.GetSubKeyNames())
            {
                using var sub = root.OpenSubKey(guid);
                if (sub is null) continue;

                string? dhcpIp = sub.GetValue("DhcpIPAddress") as string;
                string[]? staticIps = sub.GetValue("IPAddress") as string[];
                bool hasIp = (!string.IsNullOrWhiteSpace(dhcpIp) && dhcpIp != "0.0.0.0") ||
                             (staticIps is not null && staticIps.Any(ip => !string.IsNullOrWhiteSpace(ip) && ip != "0.0.0.0"));
                if (hasIp)
                {
                    paths.Add($@"{TcpInterfacesKeyPath}\{guid}");
                }
            }
        }
        catch
        {
            // Ignore errors.
        }
        return paths;
    }

    private static Dictionary<string, Dictionary<string, int?>> CaptureNagleSnapshot()
    {
        var snap = new Dictionary<string, Dictionary<string, int?>>();
        foreach (var path in EnumerateActiveTcpInterfacePaths())
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(path);
                if (key is null) continue;
                snap[path] = new Dictionary<string, int?>
                {
                    ["TcpAckFrequency"] = key.GetValue("TcpAckFrequency") is int a ? a : null,
                    ["TCPNoDelay"] = key.GetValue("TCPNoDelay") is int b ? b : null
                };
            }
            catch { }
        }
        return snap;
    }

    private static int ApplyDisableNagle()
    {
        int count = 0;
        foreach (var path in EnumerateActiveTcpInterfacePaths())
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(path, writable: true);
                if (key is not null)
                {
                    key.SetValue("TcpAckFrequency", 1, RegistryValueKind.DWord);
                    key.SetValue("TCPNoDelay", 1, RegistryValueKind.DWord);
                    count++;
                }
            }
            catch { }
        }
        return count;
    }

    private static void RestoreNagleSnapshot(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return;
        try
        {
            var snap = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, int?>>>(json!);
            if (snap is null) return;
            foreach (var (path, vals) in snap)
            {
                using var key = Registry.LocalMachine.OpenSubKey(path, writable: true);
                if (key is null) continue;
                foreach (var (name, prev) in vals)
                {
                    if (prev.HasValue) key.SetValue(name, prev.Value, RegistryValueKind.DWord);
                    else key.DeleteValue(name, throwOnMissingValue: false);
                }
            }
        }
        catch { }
    }

    private static Dictionary<string, int?> CaptureNicPowerSnapshot()
    {
        var snap = new Dictionary<string, int?>();
        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(NicClassKeyPath);
            if (root is null) return snap;
            foreach (var subName in root.GetSubKeyNames())
            {
                if (subName.Length != 4 || !subName.All(char.IsDigit)) continue;
                string fullPath = $@"{NicClassKeyPath}\{subName}";
                using var key = Registry.LocalMachine.OpenSubKey(fullPath);
                if (key?.GetValue("NetCfgInstanceId") is not string) continue;
                snap[fullPath] = key.GetValue("PnPCapabilities") is int iv ? iv : null;
            }
        }
        catch { }
        return snap;
    }

    private static int ApplyDisableNicPowerSaving()
    {
        int count = 0;
        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(NicClassKeyPath);
            if (root is null) return 0;
            foreach (var subName in root.GetSubKeyNames())
            {
                if (subName.Length != 4 || !subName.All(char.IsDigit)) continue;
                string fullPath = $@"{NicClassKeyPath}\{subName}";
                using var key = Registry.LocalMachine.OpenSubKey(fullPath, writable: true);
                if (key?.GetValue("NetCfgInstanceId") is not string) continue;
                int cur = key.GetValue("PnPCapabilities") is int iv ? iv : 0;
                key.SetValue("PnPCapabilities", cur | 0x18, RegistryValueKind.DWord);
                count++;
            }
        }
        catch { }
        return count;
    }

    private static void RestoreRegistryDWordMap(string? json, string valueName)
    {
        if (string.IsNullOrWhiteSpace(json)) return;
        try
        {
            var snap = JsonSerializer.Deserialize<Dictionary<string, int?>>(json!);
            if (snap is null) return;
            foreach (var (path, prev) in snap)
            {
                using var key = Registry.LocalMachine.OpenSubKey(path, writable: true);
                if (key is null) continue;
                if (prev.HasValue) key.SetValue(valueName, prev.Value, RegistryValueKind.DWord);
                else key.DeleteValue(valueName, throwOnMissingValue: false);
            }
        }
        catch { }
    }

    public async Task ApplyLaptopPowerModeAsync(bool onAcPower, CancellationToken cancellationToken = default)
    {
        if (onAcPower)
        {
            await TryActivateSchemeOrOverlayAsync(HighPerformanceGuid, OverlayBestPerformanceGuid, cancellationToken);
        }
        else
        {
            await HiddenProcessRunner.RunAsync("powercfg", $"/setactive {BalancedGuid}", cancellationToken: cancellationToken);
            TrySetOverlay(OverlayBetterPerformanceGuid);
        }
    }

    public Task<bool> IsHibernateEnabledAsync(CancellationToken cancellationToken = default)
    {
        string sysDrive = Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";
        return Task.FromResult(File.Exists(Path.Combine(sysDrive, "hiberfil.sys")));
    }

    private static async Task<bool> TryActivateSchemeOrOverlayAsync(string schemeGuid, string overlayGuid, CancellationToken cancellationToken)
    {
        var list = await HiddenProcessRunner.RunAsync("powercfg", "/list", cancellationToken: cancellationToken);
        if (list.StdOut.Contains(schemeGuid, StringComparison.OrdinalIgnoreCase))
        {
            var act = await HiddenProcessRunner.RunAsync("powercfg", $"/setactive {schemeGuid}", cancellationToken: cancellationToken);
            if (act.ExitCode == 0)
            {
                return true;
            }
        }

        // Modern Standby laptops/desktops may hide High Performance scheme; try duplicating first, else overlay API.
        var dup = await HiddenProcessRunner.RunAsync("powercfg", $"/duplicatescheme {schemeGuid}", cancellationToken: cancellationToken);
        if (dup.ExitCode == 0)
        {
            var match = GuidRegex().Match(dup.StdOut);
            if (match.Success)
            {
                var actDup = await HiddenProcessRunner.RunAsync("powercfg", $"/setactive {match.Value}", cancellationToken: cancellationToken);
                if (actDup.ExitCode == 0)
                {
                    return true;
                }
            }
        }

        TrySetOverlay(overlayGuid);
        return false;
    }

    private static void TrySetOverlay(string guidString)
    {
        try
        {
            var guid = Guid.Parse(guidString);
            PowerSetActiveOverlayScheme(ref guid);
        }
        catch
        {
            // Overlay API may be unsupported on older Windows 10 builds; ignore safely.
        }
    }

    private static async Task<string?> GetActiveSchemeGuidAsync(CancellationToken cancellationToken)
    {
        var res = await HiddenProcessRunner.RunAsync("powercfg", "/getactivescheme", cancellationToken: cancellationToken);
        var match = GuidRegex().Match(res.StdOut);
        return match.Success ? match.Value : null;
    }

    private static async Task<(int? Ac, int? Dc)> QueryAcDcSettingAsync(string subgroupGuid, string settingGuid, CancellationToken cancellationToken)
    {
        var res = await HiddenProcessRunner.RunAsync("powercfg", $"/query SCHEME_CURRENT {subgroupGuid} {settingGuid}", cancellationToken: cancellationToken);
        var acMatch = AcIndexRegex().Match(res.StdOut);
        var dcMatch = DcIndexRegex().Match(res.StdOut);

        int? ac = acMatch.Success && int.TryParse(acMatch.Groups[1].Value, System.Globalization.NumberStyles.HexNumber, null, out int acVal) ? acVal : null;
        int? dc = dcMatch.Success && int.TryParse(dcMatch.Groups[1].Value, System.Globalization.NumberStyles.HexNumber, null, out int dcVal) ? dcVal : null;
        return (ac, dc);
    }

    private static readonly Regex _guidRegex = new(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", RegexOptions.Compiled);
    private static readonly Regex _acIndexRegex = new(@"Current AC Power Setting Index:\s*0x([0-9a-fA-F]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex _dcIndexRegex = new(@"Current DC Power Setting Index:\s*0x([0-9a-fA-F]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static Regex GuidRegex() => _guidRegex;
    private static Regex AcIndexRegex() => _acIndexRegex;
    private static Regex DcIndexRegex() => _dcIndexRegex;
}
