using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Services;

public static class MemoryMonitorPolicy
{
    public static bool ShouldTriggerThresholdClean(
        int usedPercent,
        TraySettings settings,
        DateTime? lastAutoCleanUtc,
        DateTime nowUtc)
    {
        if (!settings.EnableThresholdAutoClean)
        {
            return false;
        }

        int threshold = WinOptSuite.Core.CompatMath.Clamp(settings.ThresholdPercent, 50, 98);
        if (usedPercent < threshold)
        {
            return false;
        }

        int cooldownMinutes = Math.Max(1, settings.CooldownMinutes);
        if (lastAutoCleanUtc.HasValue && (nowUtc - lastAutoCleanUtc.Value) < TimeSpan.FromMinutes(cooldownMinutes))
        {
            return false;
        }

        return true;
    }

    public static bool ShouldTriggerScheduledClean(
        TraySettings settings,
        DateTime? lastScheduledCleanUtc,
        DateTime nowUtc)
    {
        if (!settings.EnableScheduledClean)
        {
            return false;
        }

        int intervalMinutes = WinOptSuite.Core.CompatMath.Clamp(settings.ScheduledIntervalMinutes, 5, 1440);
        if (!lastScheduledCleanUtc.HasValue)
        {
            return false;
        }

        return (nowUtc - lastScheduledCleanUtc.Value) >= TimeSpan.FromMinutes(intervalMinutes);
    }
}
