using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Services;

public enum TweakCurrentState
{
    Unknown,
    Applied,
    NotApplied,
    Partial
}

/// <summary>
/// Inspects the real live Windows Registry, Service Control Manager, and HardwareProfile
/// to report whether each tweak is currently active on the PC.
/// </summary>
public static class TweakStateInspector
{
    private const string ExplorerFlyoutKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FlyoutMenuSettings";

    public static TweakCurrentState Inspect(
        TweakDefinition definition,
        IRegistryService registry,
        IServiceControlService services,
        HardwareProfile? profile = null)
    {
        int inspectable = 0;
        int matched = 0;

        foreach (var action in definition.Actions)
        {
            bool? state = InspectAction(action, registry, services, profile);
            if (state.HasValue)
            {
                inspectable++;
                if (state.Value) matched++;
            }
        }

        if (inspectable == 0) return TweakCurrentState.Unknown;
        if (matched == inspectable) return TweakCurrentState.Applied;
        if (matched == 0) return TweakCurrentState.NotApplied;
        return TweakCurrentState.Partial;
    }

    public static Dictionary<string, TweakCurrentState> InspectAll(
        IEnumerable<TweakDefinition> definitions,
        IRegistryService registry,
        IServiceControlService services,
        HardwareProfile? profile = null)
    {
        var map = new Dictionary<string, TweakCurrentState>(StringComparer.OrdinalIgnoreCase);
        foreach (var def in definitions)
        {
            try
            {
                map[def.Id] = Inspect(def, registry, services, profile);
            }
            catch
            {
                map[def.Id] = TweakCurrentState.Unknown;
            }
        }
        return map;
    }

    private static bool? InspectAction(
        TweakActionSpec action,
        IRegistryService registry,
        IServiceControlService services,
        HardwareProfile? profile)
    {
        switch (action.Kind)
        {
            case TweakActionKind.RegistrySet:
            {
                var read = registry.ReadValue(action.Hive, action.KeyPath, action.ValueName);
                if (!read.Exists) return false;
                if (action.ValueKind == RegistryKind.DWord && action.DWordValue.HasValue)
                {
                    return read.DWordValue == action.DWordValue.Value;
                }
                if (action.ValueKind == RegistryKind.String && action.StringValue is not null)
                {
                    return string.Equals(read.StringValue, action.StringValue, StringComparison.OrdinalIgnoreCase);
                }
                return null;
            }

            case TweakActionKind.RegistrySubkeyCreate:
                return registry.SubKeyExists(action.Hive, action.KeyPath);

            case TweakActionKind.ServiceStartup:
            {
                var mode = services.GetStartupMode(action.ServiceName);
                if (!mode.HasValue) return null;
                if (action.StartupMode == ServiceStartupMode.Manual)
                {
                    return mode.Value == ServiceStartupMode.Manual || mode.Value == ServiceStartupMode.Disabled;
                }
                return mode.Value == action.StartupMode;
            }

            case TweakActionKind.PowerConfig:
                return InspectPowerAction(action.PowerAction, registry, profile);

            default:
                return null;
        }
    }

    private static bool? InspectPowerAction(PowerActionType powerAction, IRegistryService registry, HardwareProfile? profile)
    {
        switch (powerAction)
        {
            case PowerActionType.EnableHibernation:
                return profile?.Power.HibernateEnabled;
            case PowerActionType.DisableHibernation:
                return profile is null ? null : !profile.Power.HibernateEnabled;
            case PowerActionType.LaptopForceHibernateDisableSleep:
            {
                if (profile is null) return null;
                var sleepOpt = registry.ReadValue(RegistryHiveType.Hklm, ExplorerFlyoutKey, "ShowSleepOption");
                bool sleepHidden = sleepOpt.Exists && sleepOpt.DWordValue == 0;
                return profile.Power.HibernateEnabled && sleepHidden;
            }
            default:
                return null;
        }
    }
}
