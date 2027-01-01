namespace WinOptSuite.Core.Models;

public sealed record ReleaseAssetInfo
{
    public string Name { get; init; } = "";
    public string DownloadUrl { get; init; } = "";
    public long SizeBytes { get; init; }
}

public sealed record UpdateCheckResult
{
    public bool Succeeded { get; init; }
    public bool UpdateAvailable { get; init; }
    public string CurrentVersion { get; init; } = "";
    public string LatestVersion { get; init; } = "";
    public string ReleaseUrl { get; init; } = "";
    public string ReleaseNotes { get; init; } = "";
    public ReleaseAssetInfo? TargetAsset { get; init; }
    public ReleaseAssetInfo? ChecksumAsset { get; init; }
    public string ErrorMessage { get; init; } = "";
}

public sealed record UpdateDownloadProgress(int Percent, double DownloadedMb, double TotalMb, string Stage);
