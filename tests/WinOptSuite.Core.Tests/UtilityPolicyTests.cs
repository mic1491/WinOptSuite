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

    [Theory]
    [InlineData("v1.3.1", "v1.4.0", true)]
    [InlineData("1.3.1", "v1.4.0", true)]
    [InlineData("v1.4.0", "v1.4.0", false)]
    [InlineData("v1.5.0", "v1.4.0", false)]
    [InlineData("v1.4.0-rc1", "v1.4.1", true)]
    [InlineData("invalid", "v1.4.0", false)]
    public void UpdateManifestParser_ComparesVersionsAccurately(string current, string latest, bool expectedNewer)
    {
        Assert.Equal(expectedNewer, UpdateManifestParser.IsNewerVersion(current, latest));
    }

    [Fact]
    public void UpdateManifestParser_SelectsMatchingAssetAndChecksum()
    {
        const string sampleJson = """
        {
          "tag_name": "v1.4.0",
          "html_url": "https://github.com/mic1491/WinOptSuite/releases/tag/v1.4.0",
          "body": "Auto-update release",
          "assets": [
            {
              "name": "WinOptSuite-win-x64-standalone.exe",
              "size": 162000000,
              "browser_download_url": "https://github.com/mic1491/WinOptSuite/releases/download/v1.4.0/WinOptSuite-win-x64-standalone.exe"
            },
            {
              "name": "WinOptSuite-win-x64-light.exe",
              "size": 990000,
              "browser_download_url": "https://github.com/mic1491/WinOptSuite/releases/download/v1.4.0/WinOptSuite-win-x64-light.exe"
            },
            {
              "name": "SHA256SUMS.txt",
              "size": 256,
              "browser_download_url": "https://github.com/mic1491/WinOptSuite/releases/download/v1.4.0/SHA256SUMS.txt"
            }
          ]
        }
        """;

        var standaloneRes = UpdateManifestParser.ParseGitHubReleaseJson(sampleJson, "v1.3.1", preferStandaloneAsset: true);
        Assert.True(standaloneRes.Succeeded);
        Assert.True(standaloneRes.UpdateAvailable);
        Assert.Equal("v1.4.0", standaloneRes.LatestVersion);
        Assert.Equal(UpdateManifestParser.StandaloneAssetName, standaloneRes.TargetAsset?.Name);
        Assert.Equal(UpdateManifestParser.ChecksumAssetName, standaloneRes.ChecksumAsset?.Name);

        var lightRes = UpdateManifestParser.ParseGitHubReleaseJson(sampleJson, "v1.3.1", preferStandaloneAsset: false);
        Assert.True(lightRes.UpdateAvailable);
        Assert.Equal(UpdateManifestParser.LightAssetName, lightRes.TargetAsset?.Name);

        var sameRes = UpdateManifestParser.ParseGitHubReleaseJson(sampleJson, "v1.4.0", preferStandaloneAsset: true);
        Assert.False(sameRes.UpdateAvailable);
    }

    [Fact]
    public void UpdateManifestParser_ParsesSha256SumsFile()
    {
        string hashA = new string('a', 64);
        string hashB = new string('B', 64);
        string sums = $"{hashA}  WinOptSuite-win-x64-standalone.exe\n{hashB} *WinOptSuite-win-x64-light.exe\n";

        Assert.Equal(hashA, UpdateManifestParser.ParseExpectedSha256(sums, "WinOptSuite-win-x64-standalone.exe"));
        Assert.Equal(hashB.ToLowerInvariant(), UpdateManifestParser.ParseExpectedSha256(sums, "WinOptSuite-win-x64-light.exe"));
        Assert.Null(UpdateManifestParser.ParseExpectedSha256(sums, "other.exe"));
    }
}
