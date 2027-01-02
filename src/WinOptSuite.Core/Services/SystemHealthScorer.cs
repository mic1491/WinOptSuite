using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Services;

public enum HealthIssueSeverity
{
    Info,
    Warning,
    Critical
}

public sealed record HealthFinding(
    HealthIssueSeverity Severity,
    string MessageKey,
    int PenaltyPoints,
    string? Arg0 = null);

public sealed record SystemHealthAssessment(
    int Score,
    string GradeKey,
    IReadOnlyList<HealthFinding> Findings);

public sealed record OptimizationBeforeAfterReport(
    string ModeName,
    int AppliedCount,
    int SkippedCount,
    int FailedCount,
    string? BatchId,
    int RamBeforePercent,
    int RamAfterPercent,
    double RamAvailBeforeGb,
    double RamAvailAfterGb,
    double? SystemFreeBeforeGb,
    double? SystemFreeAfterGb,
    bool IsDryRun)
{
    public double FreedDiskMb => SystemFreeBeforeGb.HasValue && SystemFreeAfterGb.HasValue
        ? Math.Max(0, (SystemFreeAfterGb.Value - SystemFreeBeforeGb.Value) * 1024.0)
        : 0;

    public int RamPercentDelta => RamBeforePercent - RamAfterPercent;
}

public static class SystemHealthScorer
{
    public static SystemHealthAssessment Evaluate(
        HardwareProfile profile,
        int enabledStartupCount,
        double? systemDriveFreeGb = null,
        int recentCrashCount = 0)
    {
        var findings = new List<HealthFinding>();
        int score = 100;

        // 1. RAM pressure
        if (profile.Ram.UsedPercent >= 85)
        {
            score -= 14;
            findings.Add(new HealthFinding(HealthIssueSeverity.Warning, "health.issue_ram_high", 14, $"{profile.Ram.UsedPercent}%"));
        }
        else if (profile.Ram.Tier == RamTier.Low8GbOrLess && profile.Ram.UsedPercent >= 72)
        {
            score -= 10;
            findings.Add(new HealthFinding(HealthIssueSeverity.Warning, "health.issue_ram_8gb", 10, $"{profile.Ram.UsedPercent}%"));
        }

        // 2. Startup bloat
        if (enabledStartupCount >= 12)
        {
            score -= 12;
            findings.Add(new HealthFinding(HealthIssueSeverity.Warning, "health.issue_startup_high", 12, enabledStartupCount.ToString()));
        }
        else if (enabledStartupCount >= 8)
        {
            score -= 6;
            findings.Add(new HealthFinding(HealthIssueSeverity.Info, "health.issue_startup_med", 6, enabledStartupCount.ToString()));
        }

        // 3. SSD TRIM check
        if (profile.PrimaryDiskType == DiskMediaType.Ssd && !profile.TrimEnabled)
        {
            score -= 15;
            findings.Add(new HealthFinding(HealthIssueSeverity.Critical, "health.issue_trim_off", 15));
        }

        // 4. System drive free space
        if (systemDriveFreeGb.HasValue)
        {
            if (systemDriveFreeGb.Value < 15.0)
            {
                score -= 18;
                findings.Add(new HealthFinding(HealthIssueSeverity.Critical, "health.issue_disk_crit", 18, $"{systemDriveFreeGb.Value:F1} GB"));
            }
            else if (systemDriveFreeGb.Value < 30.0)
            {
                score -= 8;
                findings.Add(new HealthFinding(HealthIssueSeverity.Warning, "health.issue_disk_low", 8, $"{systemDriveFreeGb.Value:F1} GB"));
            }
        }

        // 5. Laptop hibernation protection
        bool isLaptop = profile.Power.HasBattery || profile.Power.FormFactor == FormFactor.Laptop;
        if (isLaptop && !profile.Power.HibernateEnabled)
        {
            score -= 10;
            findings.Add(new HealthFinding(HealthIssueSeverity.Warning, "health.issue_laptop_hib_off", 10));
        }

        // 6. Recent BSOD / crash events
        if (recentCrashCount >= 3)
        {
            score -= 18;
            findings.Add(new HealthFinding(HealthIssueSeverity.Critical, "health.issue_crashes", 18, recentCrashCount.ToString()));
        }
        else if (recentCrashCount >= 1)
        {
            score -= 10;
            findings.Add(new HealthFinding(HealthIssueSeverity.Warning, "health.issue_crashes", 10, recentCrashCount.ToString()));
        }

        score = CompatMath.Clamp(score, 0, 100);

        string gradeKey = score switch
        {
            >= 85 => "health.grade_excellent",
            >= 70 => "health.grade_good",
            >= 50 => "health.grade_fair",
            _ => "health.grade_attention"
        };

        return new SystemHealthAssessment(score, gradeKey, findings);
    }
}
