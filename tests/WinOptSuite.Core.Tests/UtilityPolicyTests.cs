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

    [Theory]
    [InlineData(100, 100, 0, 200, 200, 0, 0)]      // 100% idle
    [InlineData(100, 100, 0, 150, 175, 25, 50)]    // total=100, idle=50 -> 50% busy
    [InlineData(100, 100, 0, 100, 150, 50, 100)]   // total=100, idle=0 -> 100% busy
    [InlineData(100, 100, 0, 100, 100, 0, 0)]      // zero delta guard
    [InlineData(200, 200, 50, 100, 100, 50, 0)]    // counter wrap/rollback guard
    public void CpuUsageCalculator_ComputesAccuratePercentages(
        ulong pIdle, ulong pKernel, ulong pUser,
        ulong cIdle, ulong cKernel, ulong cUser,
        int expected)
    {
        Assert.Equal(expected, CpuUsageCalculator.ComputeUsagePercent(pIdle, pKernel, pUser, cIdle, cKernel, cUser));
    }
}
