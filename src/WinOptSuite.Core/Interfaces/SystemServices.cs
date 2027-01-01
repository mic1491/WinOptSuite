using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Interfaces;

public interface IBackupStore
{
    BackupHistoryFile Load();
    void Save(BackupHistoryFile history);
    void AppendRecord(TweakChangeRecord record);
}

public interface ISettingsStore
{
    AppSettings Load();
    void Save(AppSettings settings);
}

public interface IMemoryCleaner
{
    Task<MemoryCleanResult> CleanAsync(MemoryCleanTrigger trigger, bool cleanStandbyList, CancellationToken cancellationToken = default);
}

public interface IStartupManager
{
    Task<IReadOnlyList<StartupItem>> GetItemsAsync(CancellationToken cancellationToken = default);
    Task SetEnabledAsync(StartupItem item, bool enabled, CancellationToken cancellationToken = default);
}

public interface IAppxManager
{
    Task<IReadOnlyList<InstalledAppxItem>> ScanInstalledBloatwareAsync(CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Message)> RemovePackageAsync(InstalledAppxItem item, CancellationToken cancellationToken = default);
}

public interface IAutostartTaskService
{
    bool IsRegistered();
    Task<bool> SetEnabledAsync(bool enabled, string executablePath, bool runElevatedIfAdmin, CancellationToken cancellationToken = default);
}
