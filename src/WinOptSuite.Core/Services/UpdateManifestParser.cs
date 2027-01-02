using System.Text.Json;
using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Services;

public static class UpdateManifestParser
{
    public const string StandaloneAssetName = "WinOptSuite-win-x64-standalone.exe";
    public const string LightAssetName = "WinOptSuite-win-x64-light.exe";
    public const string ChecksumAssetName = "SHA256SUMS.txt";

    public static bool IsNewerVersion(string currentVersion, string latestTag)
    {
        if (!TryParseSemVer(currentVersion, out var cur) || !TryParseSemVer(latestTag, out var latest))
        {
            return false;
        }

        return latest > cur;
    }

    public static bool TryParseSemVer(string? raw, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(raw)) return false;

        string cleaned = raw!.Trim();
        if (cleaned.StartsWith("v", StringComparison.OrdinalIgnoreCase))
        {
            cleaned = cleaned[1..];
        }

        int dashIdx = cleaned.IndexOf('-');
        if (dashIdx >= 0) cleaned = cleaned[..dashIdx];
        int plusIdx = cleaned.IndexOf('+');
        if (plusIdx >= 0) cleaned = cleaned[..plusIdx];

        string[] parts = cleaned.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2 || parts.Length > 4) return false;

        int[] nums = new int[3];
        for (int i = 0; i < Math.Min(3, parts.Length); i++)
        {
            if (!int.TryParse(parts[i], out nums[i]) || nums[i] < 0) return false;
        }

        version = new Version(nums[0], nums[1], nums[2]);
        return true;
    }

    public static UpdateCheckResult ParseGitHubReleaseJson(string json, string currentVersion, bool preferStandaloneAsset)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        string tagName = root.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
        string htmlUrl = root.TryGetProperty("html_url", out var u) ? u.GetString() ?? "" : "";
        string body = root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";

        var assets = new List<ReleaseAssetInfo>();
        if (root.TryGetProperty("assets", out var assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in assetsEl.EnumerateArray())
            {
                string name = item.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                string dl = item.TryGetProperty("browser_download_url", out var d) ? d.GetString() ?? "" : "";
                long size = item.TryGetProperty("size", out var s) && s.TryGetInt64(out long sv) ? sv : 0;
                if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(dl))
                {
                    assets.Add(new ReleaseAssetInfo { Name = name, DownloadUrl = dl, SizeBytes = size });
                }
            }
        }

        string preferredName = preferStandaloneAsset ? StandaloneAssetName : LightAssetName;
        string fallbackName = preferStandaloneAsset ? LightAssetName : StandaloneAssetName;

        var targetAsset = assets.FirstOrDefault(a => a.Name.Equals(preferredName, StringComparison.OrdinalIgnoreCase))
            ?? assets.FirstOrDefault(a => a.Name.Equals(fallbackName, StringComparison.OrdinalIgnoreCase));

        var checksumAsset = assets.FirstOrDefault(a => a.Name.Equals(ChecksumAssetName, StringComparison.OrdinalIgnoreCase));

        bool isNewer = IsNewerVersion(currentVersion, tagName);
        return new UpdateCheckResult
        {
            Succeeded = true,
            UpdateAvailable = isNewer && targetAsset is not null,
            CurrentVersion = currentVersion,
            LatestVersion = tagName,
            ReleaseUrl = htmlUrl,
            ReleaseNotes = body,
            TargetAsset = targetAsset,
            ChecksumAsset = checksumAsset
        };
    }

    public static string? ParseExpectedSha256(string sha256SumsContent, string targetFileName)
    {
        if (string.IsNullOrWhiteSpace(sha256SumsContent) || string.IsNullOrWhiteSpace(targetFileName))
        {
            return null;
        }

        foreach (var rawLine in sha256SumsContent.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string line = rawLine.Trim();
            if (string.IsNullOrEmpty(line)) continue;

            // Format: "<64-hex>  <filename>" or "<64-hex> *<filename>"
            string[] parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;

            string hash = parts[0].Trim();
            string file = parts[^1].Trim().TrimStart('*');
            if (hash.Length == 64 && file.Equals(targetFileName, StringComparison.OrdinalIgnoreCase))
            {
                return hash.ToLowerInvariant();
            }
        }

        return null;
    }
}
