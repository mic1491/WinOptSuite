using System.Runtime.Versioning;
using System.Text.Json;
using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;
using WinOptSuite.Core.Services;

namespace WinOptSuite.App.Services.Windows;

[SupportedOSPlatform("windows")]
public sealed class WindowsAppxManager : IAppxManager
{
    public async Task<IReadOnlyList<InstalledAppxItem>> ScanInstalledBloatwareAsync(CancellationToken cancellationToken = default)
    {
        const string script = "Get-AppxPackage | Select-Object Name,PackageFullName,Version | ConvertTo-Json -Compress";
        var res = await HiddenProcessRunner.RunAsync(
            "powershell.exe",
            $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -Command \"{script}\"",
            timeoutMs: 30000,
            cancellationToken: cancellationToken);

        var installed = new List<InstalledAppxItem>();
        if (res.ExitCode != 0 || string.IsNullOrWhiteSpace(res.StdOut))
        {
            return installed;
        }

        try
        {
            using var doc = JsonDocument.Parse(res.StdOut);
            var elements = doc.RootElement.ValueKind == JsonValueKind.Array
                ? doc.RootElement.EnumerateArray().ToList()
                : new List<JsonElement> { doc.RootElement };

            foreach (var elem in elements)
            {
                string name = elem.TryGetProperty("Name", out var n) ? n.GetString() ?? "" : "";
                string fullName = elem.TryGetProperty("PackageFullName", out var f) ? f.GetString() ?? "" : "";
                string version = elem.TryGetProperty("Version", out var v) ? v.GetString() ?? "" : "";

                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(fullName) || AppxCatalog.IsProtected(name))
                {
                    continue;
                }

                var entry = AppxCatalog.RemovableEntries.FirstOrDefault(e =>
                    name.StartsWith(e.PackageNamePrefix, StringComparison.OrdinalIgnoreCase));

                if (entry is not null && !installed.Any(i => i.PackageFullName.Equals(fullName, StringComparison.OrdinalIgnoreCase)))
                {
                    installed.Add(new InstalledAppxItem
                    {
                        CatalogEntry = entry,
                        PackageFullName = fullName,
                        Version = version,
                        IsInstalled = true
                    });
                }
            }
        }
        catch
        {
            // Ignore malformed JSON edge cases safely.
        }

        return installed.OrderBy(i => i.CatalogEntry.Category).ThenBy(i => i.CatalogEntry.PackageNamePrefix).ToList();
    }

    public async Task<(bool Succeeded, string Message)> RemovePackageAsync(InstalledAppxItem item, CancellationToken cancellationToken = default)
    {
        if (AppxCatalog.IsProtected(item.PackageFullName))
        {
            return (false, "Protected package refused.");
        }

        string safeFullName = item.PackageFullName.Replace("'", "''");
        string command = $"Remove-AppxPackage -Package '{safeFullName}' -ErrorAction Stop";

        var res = await HiddenProcessRunner.RunAsync(
            "powershell.exe",
            $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -Command \"{command}\"",
            timeoutMs: 30000,
            cancellationToken: cancellationToken);

        return res.ExitCode == 0
            ? (true, item.PackageFullName)
            : (false, string.IsNullOrWhiteSpace(res.StdErr) ? $"ExitCode={res.ExitCode}" : res.StdErr.Trim());
    }
}
