using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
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
                int monMin = Math.Clamp(settings.DesktopMonitorTimeoutMinutes, 0, 1440);
                int slpMin = Math.Clamp(settings.DesktopSleepTimeoutMinutes, 0, 1440);
                await HiddenProcessRunner.RunAsync("powercfg", $"/change monitor-timeout-ac {monMin}", cancellationToken: cancellationToken);
                await HiddenProcessRunner.RunAsync("powercfg", $"/change standby-timeout-ac {slpMin}", cancellationToken: cancellationToken);
                return $"AC Monitor={monMin}m, Sleep={slpMin}m";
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
        }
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

    [GeneratedRegex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
    private static partial Regex GuidRegex();

    [GeneratedRegex(@"Current AC Power Setting Index:\s*0x([0-9a-fA-F]+)", RegexOptions.IgnoreCase)]
    private static partial Regex AcIndexRegex();

    [GeneratedRegex(@"Current DC Power Setting Index:\s*0x([0-9a-fA-F]+)", RegexOptions.IgnoreCase)]
    private static partial Regex DcIndexRegex();
}
