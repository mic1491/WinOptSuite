using WinOptSuite.Core.Models;
using WinOptSuite.Core.Services;

namespace WinOptSuite.Core.Tests;

public sealed class UtilityPolicyTests
{
    [Fact]
    public void StartupApprovalCodec_RoundTripsEnabledAndDisabled()
    {
        Assert.True(StartupApprovalCodec.IsEnabled(null));
        Assert.True(StartupApprovalCodec.IsEnabled(Array.Empty<byte>()));

        var enabled = StartupApprovalCodec.CreateEnabledBytes();
        Assert.Equal(StartupApprovalCodec.EntryLength, enabled.Length);
        Assert.True(StartupApprovalCodec.IsEnabled(enabled));

        var disabled = StartupApprovalCodec.CreateDisabledBytes(DateTime.UtcNow);
        Assert.Equal(StartupApprovalCodec.EntryLength, disabled.Length);
        Assert.False(StartupApprovalCodec.IsEnabled(disabled));
    }

    [Fact]
    public void MemoryMonitorPolicy_RespectsThresholdAndCooldown()
    {
        var now = new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var settings = new TraySettings
        {
            EnableThresholdAutoClean = true,
            ThresholdPercent = 80,
            CooldownMinutes = 5
        };

        Assert.False(MemoryMonitorPolicy.ShouldTriggerThresholdClean(79, settings, null, now));
        Assert.True(MemoryMonitorPolicy.ShouldTriggerThresholdClean(80, settings, null, now));
        Assert.False(MemoryMonitorPolicy.ShouldTriggerThresholdClean(90, settings, now.AddMinutes(-3), now));
        Assert.True(MemoryMonitorPolicy.ShouldTriggerThresholdClean(90, settings, now.AddMinutes(-6), now));

        settings.EnableThresholdAutoClean = false;
        Assert.False(MemoryMonitorPolicy.ShouldTriggerThresholdClean(95, settings, null, now));
    }

    [Fact]
    public void MemoryMonitorPolicy_RespectsScheduledInterval()
    {
        var now = new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var settings = new TraySettings
        {
            EnableScheduledClean = true,
            ScheduledIntervalMinutes = 30
        };

        Assert.False(MemoryMonitorPolicy.ShouldTriggerScheduledClean(settings, null, now));
        Assert.False(MemoryMonitorPolicy.ShouldTriggerScheduledClean(settings, now.AddMinutes(-20), now));
        Assert.True(MemoryMonitorPolicy.ShouldTriggerScheduledClean(settings, now.AddMinutes(-30), now));
    }
}
