using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;
using WinOptSuite.Core.Services;

namespace WinOptSuite.App.Services.Windows;

[SupportedOSPlatform("windows")]
public sealed class WindowsAppUpdateService : IAppUpdateService
{
    public const string LatestReleaseApiUrl = "https://api.github.com/repos/mic1491/WinOptSuite/releases/latest";

    private static readonly HttpClient Http = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("WinOptSuite", "1.4"));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    public async Task<UpdateCheckResult> CheckForUpdateAsync(
        string currentVersion,
        bool preferStandaloneAsset,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var resp = await Http.GetAsync(LatestReleaseApiUrl, cancellationToken).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                return new UpdateCheckResult
                {
                    Succeeded = false,
                    CurrentVersion = currentVersion,
                    ErrorMessage = $"GitHub API HTTP {(int)resp.StatusCode} ({resp.ReasonPhrase})"
                };
            }

            string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            return UpdateManifestParser.ParseGitHubReleaseJson(json, currentVersion, preferStandaloneAsset);
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult
            {
                Succeeded = false,
                CurrentVersion = currentVersion,
                ErrorMessage = ex.Message
            };
        }
    }

    public async Task<(bool Succeeded, string Message)> DownloadVerifyAndStageUpdateAsync(
        UpdateCheckResult update,
        string targetExecutablePath,
        IProgress<UpdateDownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (update.TargetAsset is null || string.IsNullOrWhiteSpace(update.TargetAsset.DownloadUrl))
        {
            return (false, "No downloadable asset found in release.");
        }

        if (!IsTrustedGitHubUrl(update.TargetAsset.DownloadUrl))
        {
            return (false, "Untrusted download URL refused.");
        }

        string? targetDir = Path.GetDirectoryName(targetExecutablePath);
        if (string.IsNullOrWhiteSpace(targetDir) || !CanWriteToDirectory(targetDir))
        {
            return (false, "Target folder is not writable. Please restart WinOptSuite as Administrator and retry.");
        }

        string updatesDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinOptSuite", "updates");
        Directory.CreateDirectory(updatesDir);
        string stagedPath = Path.Combine(updatesDir, $"{update.TargetAsset.Name}.{update.LatestVersion}.new");

        try
        {
            // 1. Download executable with progress
            using (var resp = await Http.GetAsync(update.TargetAsset.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
            {
                resp.EnsureSuccessStatusCode();
                long totalBytes = resp.Content.Headers.ContentLength ?? update.TargetAsset.SizeBytes;
                double totalMb = totalBytes > 0 ? totalBytes / (1024.0 * 1024.0) : 0;

                using var netStream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false);
                using var fileStream = new FileStream(stagedPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);

                byte[] buffer = new byte[81920];
                long downloaded = 0;
                int lastReportedPct = -1;
                int read;
                while ((read = await netStream.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    await fileStream.WriteAsync(buffer, 0, read, cancellationToken).ConfigureAwait(false);
                    downloaded += read;

                    int pct = totalBytes > 0 ? (int)WinOptSuite.Core.CompatMath.Clamp(downloaded * 100L / totalBytes, 0, 100) : 0;
                    if (pct != lastReportedPct)
                    {
                        lastReportedPct = pct;
                        progress?.Report(new UpdateDownloadProgress(pct, downloaded / (1024.0 * 1024.0), totalMb, "downloading"));
                    }
                }
            }

            // 2. Verify SHA-256 checksum if SHA256SUMS.txt is provided
            if (update.ChecksumAsset is not null && IsTrustedGitHubUrl(update.ChecksumAsset.DownloadUrl))
            {
                progress?.Report(new UpdateDownloadProgress(100, 0, 0, "verifying"));
                string sumsText = await Http.GetStringAsync(update.ChecksumAsset.DownloadUrl).ConfigureAwait(false);
                string? expectedHash = UpdateManifestParser.ParseExpectedSha256(sumsText, update.TargetAsset.Name);

                if (!string.IsNullOrWhiteSpace(expectedHash))
                {
                    using var fs = File.OpenRead(stagedPath);
                    using var sha = SHA256.Create();
                    byte[] hashBytes = sha.ComputeHash(fs);
                    string actualHash = BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant();
                    if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                    {
                        TryDelete(stagedPath);
                        return (false, $"SHA-256 mismatch! Expected {expectedHash![..12]}..., got {actualHash[..12]}...");
                    }
                }
            }

            // 3. Stage hidden PowerShell self-replace script and launch it
            LaunchHiddenSelfReplaceScript(stagedPath, targetExecutablePath, Process.GetCurrentProcess().Id);
            return (true, "Update staged and verified.");
        }
        catch (Exception ex)
        {
            TryDelete(stagedPath);
            return (false, ex.Message);
        }
    }

    private static void LaunchHiddenSelfReplaceScript(string stagedNewExe, string targetExe, int currentPid)
    {
        string scriptPath = Path.Combine(Path.GetTempPath(), $"WinOptSuite_Update_{Guid.NewGuid():N}.ps1");
        string safeNew = stagedNewExe.Replace("'", "''");
        string safeTarget = targetExe.Replace("'", "''");
        string safeBackup = (targetExe + ".old").Replace("'", "''");

        string script = $$"""
            $ErrorActionPreference = 'SilentlyContinue'
            $pidToWait = {{currentPid}}
            for ($i = 0; $i -lt 40; $i++) {
                if (-not (Get-Process -Id $pidToWait -ErrorAction SilentlyContinue)) { break }
                Start-Sleep -Milliseconds 300
            }
            $replaced = $false
            for ($attempt = 0; $attempt -lt 15; $attempt++) {
                try {
                    if (Test-Path -LiteralPath '{{safeBackup}}') { Remove-Item -LiteralPath '{{safeBackup}}' -Force -ErrorAction SilentlyContinue }
                    if (Test-Path -LiteralPath '{{safeTarget}}') { Move-Item -LiteralPath '{{safeTarget}}' -Destination '{{safeBackup}}' -Force -ErrorAction Stop }
                    Move-Item -LiteralPath '{{safeNew}}' -Destination '{{safeTarget}}' -Force -ErrorAction Stop
                    $replaced = $true
                    break
                } catch {
                    Start-Sleep -Milliseconds 500
                }
            }
            if ($replaced) {
                Remove-Item -LiteralPath '{{safeBackup}}' -Force -ErrorAction SilentlyContinue
                Start-Process -FilePath '{{safeTarget}}'
            } elseif (Test-Path -LiteralPath '{{safeBackup}}') {
                Move-Item -LiteralPath '{{safeBackup}}' -Destination '{{safeTarget}}' -Force -ErrorAction SilentlyContinue
            }
            Remove-Item -LiteralPath $MyInvocation.MyCommand.Path -Force -ErrorAction SilentlyContinue
            """;

        File.WriteAllText(scriptPath, script, Encoding.UTF8);

        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        Process.Start(psi);
    }

    private static bool IsTrustedGitHubUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && (uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase));

    private static bool CanWriteToDirectory(string dir)
    {
        string probe = Path.Combine(dir, $".winoptsuite_write_test_{Guid.NewGuid():N}");
        try
        {
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
