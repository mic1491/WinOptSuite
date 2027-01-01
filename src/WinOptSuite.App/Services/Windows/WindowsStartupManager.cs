using System.Runtime.Versioning;
using Microsoft.Win32;
using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;
using WinOptSuite.Core.Services;

namespace WinOptSuite.App.Services.Windows;

[SupportedOSPlatform("windows")]
public sealed class WindowsStartupManager : IStartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunWow64Key = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedRunKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string ApprovedRun32Key = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32";
    private const string ApprovedFolderKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";

    public Task<IReadOnlyList<StartupItem>> GetItemsAsync(CancellationToken cancellationToken = default) =>
        Task.Run<IReadOnlyList<StartupItem>>(() =>
        {
            var items = new List<StartupItem>();

            ReadRunKey(items, RegistryHive.CurrentUser, RunKey, ApprovedRunKey, StartupLocation.HkcuRun);
            ReadRunKey(items, RegistryHive.LocalMachine, RunKey, ApprovedRunKey, StartupLocation.HklmRun);
            ReadRunKey(items, RegistryHive.LocalMachine, RunWow64Key, ApprovedRun32Key, StartupLocation.HklmRunWow64);

            ReadStartupFolder(items, Environment.GetFolderPath(Environment.SpecialFolder.Startup), RegistryHive.CurrentUser, StartupLocation.UserStartupFolder);
            ReadStartupFolder(items, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), RegistryHive.LocalMachine, StartupLocation.CommonStartupFolder);

            return items.OrderBy(i => i.Location).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }, cancellationToken);

    public Task SetEnabledAsync(StartupItem item, bool enabled, CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            var hive = item.RequiresAdmin ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var approvedKey = baseKey.CreateSubKey(item.ApprovedKeyPath, writable: true)
                ?? throw new InvalidOperationException($"Unable to open {hive}\\{item.ApprovedKeyPath}");

            byte[] bytes = enabled
                ? StartupApprovalCodec.CreateEnabledBytes()
                : StartupApprovalCodec.CreateDisabledBytes(DateTime.UtcNow);

            approvedKey.SetValue(item.ApprovedValueName, bytes, RegistryValueKind.Binary);
        }, cancellationToken);

    private static void ReadRunKey(
        List<StartupItem> items,
        RegistryHive hive,
        string runPath,
        string approvedPath,
        StartupLocation location)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var runKey = baseKey.OpenSubKey(runPath, writable: false);
            if (runKey is null)
            {
                return;
            }

            using var approvedKey = baseKey.OpenSubKey(approvedPath, writable: false);
            foreach (var name in runKey.GetValueNames())
            {
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                string command = runKey.GetValue(name)?.ToString() ?? "";
                byte[]? approvedBytes = approvedKey?.GetValue(name) as byte[];
                bool isEnabled = StartupApprovalCodec.IsEnabled(approvedBytes);

                items.Add(new StartupItem
                {
                    Id = $"{location}:{name}",
                    Name = name,
                    Command = command,
                    Location = location,
                    IsEnabled = isEnabled,
                    ApprovedKeyPath = approvedPath,
                    ApprovedValueName = name
                });
            }
        }
        catch
        {
            // Skip unreadable keys cleanly.
        }
    }

    private static void ReadStartupFolder(
        List<StartupItem> items,
        string folderPath,
        RegistryHive hive,
        StartupLocation location)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            return;
        }

        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var approvedKey = baseKey.OpenSubKey(ApprovedFolderKey, writable: false);

            foreach (var file in Directory.EnumerateFiles(folderPath))
            {
                string fileName = Path.GetFileName(file);
                if (string.Equals(fileName, "desktop.ini", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                byte[]? approvedBytes = approvedKey?.GetValue(fileName) as byte[];
                bool isEnabled = StartupApprovalCodec.IsEnabled(approvedBytes);

                items.Add(new StartupItem
                {
                    Id = $"{location}:{fileName}",
                    Name = Path.GetFileNameWithoutExtension(fileName),
                    Command = file,
                    Location = location,
                    IsEnabled = isEnabled,
                    ApprovedKeyPath = ApprovedFolderKey,
                    ApprovedValueName = fileName
                });
            }
        }
        catch
        {
            // Skip inaccessible folder entries.
        }
    }
}
