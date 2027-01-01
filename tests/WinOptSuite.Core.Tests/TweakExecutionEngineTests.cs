using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;
using WinOptSuite.Core.Services;

namespace WinOptSuite.Core.Tests;

public sealed class TweakExecutionEngineTests
{
    [Fact]
    public async Task DryRun_MakesZeroSystemWrites()
    {
        var reg = new FakeRegistryService();
        var svc = new FakeServiceControlService();
        var pwr = new FakePowerConfigService();
        var rp = new FakeRestorePointService();
        var tmp = new FakeTempCleanupService();
        var store = new FakeBackupStore();
        var engine = new TweakExecutionEngine(reg, svc, pwr, rp, tmp, store, new LocalizationService("en-US"));

        var result = await engine.ApplyAsync(
            OptimizationMode.DesktopPerformance,
            new[]
            {
                TweakCatalog.All.First(t => t.Id == "ux_menu_show_delay"),
                TweakCatalog.All.First(t => t.Id == "svc_telemetry_manual"),
                TweakCatalog.All.First(t => t.Id == "pwr_disable_hibernation")
            },
            new AppSettings { CreateRestorePointBeforeApply = true },
            dryRun: true);

        Assert.True(result.DryRun);
        Assert.Equal(3, result.AppliedCount);
        Assert.Equal(0, rp.CallCount);
        Assert.Equal(0, reg.WriteCount);
        Assert.Equal(0, svc.WriteCount);
        Assert.Equal(0, pwr.ApplyCount);
        Assert.Empty(store.Load().Records);
    }

    [Fact]
    public async Task ApplyAndRevertSingleRecord_RestoresExactValuesAndDeletesNewKeys()
    {
        var reg = new FakeRegistryService();
        reg.Seed(RegistryHiveType.Hkcu, @"Control Panel\Desktop", "MenuShowDelay", RegistryKind.String, stringValue: "400");

        var svc = new FakeServiceControlService();
        svc.Seed("DiagTrack", ServiceStartupMode.Automatic);

        var pwr = new FakePowerConfigService { HibernateEnabled = true };
        var rp = new FakeRestorePointService();
        var tmp = new FakeTempCleanupService();
        var store = new FakeBackupStore();
        var engine = new TweakExecutionEngine(reg, svc, pwr, rp, tmp, store, new LocalizationService("zh-TW"));

        var tweaks = new[]
        {
            TweakCatalog.All.First(t => t.Id == "ux_menu_show_delay"),      // existed before: "400"
            TweakCatalog.All.First(t => t.Id == "bg_startup_delay"),        // did NOT exist before
            TweakCatalog.All.First(t => t.Id == "svc_telemetry_manual"),    // DiagTrack: Automatic
            TweakCatalog.All.First(t => t.Id == "pwr_disable_hibernation")  // Hibernate: true
        };

        var applyResult = await engine.ApplyAsync(
            OptimizationMode.DesktopPerformance,
            tweaks,
            new AppSettings { CreateRestorePointBeforeApply = true },
            dryRun: false);

        Assert.Equal(1, rp.CallCount);
        Assert.Equal(4, applyResult.AppliedCount);
        Assert.Equal(0, applyResult.FailedCount);
        Assert.Equal("0", reg.ReadValue(RegistryHiveType.Hkcu, @"Control Panel\Desktop", "MenuShowDelay").StringValue);
        Assert.True(reg.ReadValue(RegistryHiveType.Hkcu, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec").Exists);
        Assert.Equal(ServiceStartupMode.Manual, svc.GetStartupMode("DiagTrack"));
        Assert.False(pwr.HibernateEnabled);

        // Revert single item: bg_startup_delay (should be deleted because it did not exist before)
        var startupRecord = store.Load().Records.Single(r => r.TweakId == "bg_startup_delay");
        var revertOne = await engine.RevertRecordAsync(startupRecord.RecordId);
        Assert.Equal(1, revertOne.RevertedCount);
        Assert.False(reg.ReadValue(RegistryHiveType.Hkcu, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec").Exists);
        Assert.True(store.Load().Records.Single(r => r.RecordId == startupRecord.RecordId).IsReverted);

        // Revert whole batch: remaining 3 items should revert to original values
        var revertBatch = await engine.RevertBatchAsync(applyResult.BatchId);
        Assert.Equal(0, revertBatch.FailedCount);
        Assert.Equal("400", reg.ReadValue(RegistryHiveType.Hkcu, @"Control Panel\Desktop", "MenuShowDelay").StringValue);
        Assert.Equal(ServiceStartupMode.Automatic, svc.GetStartupMode("DiagTrack"));
        Assert.True(pwr.HibernateEnabled);
        Assert.All(store.Load().Records, r => Assert.True(r.IsReverted));
    }

    [Fact]
    public async Task Win11ClassicContextMenu_CreatesSubkeyRestartsExplorerAndDeletesTreeOnRevert()
    {
        var reg = new FakeRegistryService();
        var engine = new TweakExecutionEngine(
            reg,
            new FakeServiceControlService(),
            new FakePowerConfigService(),
            new FakeRestorePointService(),
            new FakeTempCleanupService(),
            new FakeBackupStore(),
            new LocalizationService("zh-TW"));

        var tweak = TweakCatalog.All.Single(t => t.Id == "ux_win11_classic_context_menu");
        var apply = await engine.ApplyAsync(OptimizationMode.DesktopPerformance, new[] { tweak }, new AppSettings { CreateRestorePointBeforeApply = false }, dryRun: false);

        Assert.Equal(1, apply.AppliedCount);
        Assert.Equal(1, reg.ExplorerRestartCount);
        Assert.True(reg.SubKeyExists(RegistryHiveType.Hkcu, @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32"));

        var revert = await engine.RevertBatchAsync(apply.BatchId);
        Assert.Equal(1, revert.RevertedCount);
        Assert.Equal(2, reg.ExplorerRestartCount);
        Assert.Contains(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}", reg.DeletedTrees);
        Assert.False(reg.SubKeyExists(RegistryHiveType.Hkcu, @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32"));
    }

    private sealed class FakeRegistryService : IRegistryService
    {
        private readonly Dictionary<string, RegistryValueReadResult> _store = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _keys = new(StringComparer.OrdinalIgnoreCase);
        public List<string> DeletedTrees { get; } = new();
        public int WriteCount { get; private set; }
        public int BroadcastCount { get; private set; }
        public int ExplorerRestartCount { get; private set; }

        public bool SubKeyExists(RegistryHiveType hive, string keyPath) => _keys.Contains($"{hive}|{keyPath}");

        public void Seed(RegistryHiveType hive, string key, string name, RegistryKind kind, int? dwordValue = null, string? stringValue = null)
        {
            _keys.Add($"{hive}|{key}");
            _store[Key(hive, key, name)] = new RegistryValueReadResult
            {
                Exists = true,
                Kind = kind,
                DWordValue = dwordValue,
                StringValue = stringValue
            };
        }

        public RegistryValueReadResult ReadValue(RegistryHiveType hive, string keyPath, string valueName) =>
            _store.TryGetValue(Key(hive, keyPath, valueName), out var res)
                ? res
                : new RegistryValueReadResult { Exists = false };

        public void WriteValue(RegistryHiveType hive, string keyPath, string valueName, RegistryKind kind, int? dwordValue = null, string? stringValue = null, long? qwordValue = null, byte[]? binaryValue = null)
        {
            WriteCount++;
            _keys.Add($"{hive}|{keyPath}");
            _store[Key(hive, keyPath, valueName)] = new RegistryValueReadResult
            {
                Exists = true,
                Kind = kind,
                DWordValue = dwordValue,
                StringValue = stringValue,
                QWordValue = qwordValue,
                BinaryValue = binaryValue
            };
        }

        public void DeleteValue(RegistryHiveType hive, string keyPath, string valueName) =>
            _store.Remove(Key(hive, keyPath, valueName));

        public void DeleteSubKeyTree(RegistryHiveType hive, string keyPath)
        {
            DeletedTrees.Add(keyPath);
            string prefix = $"{hive}|{keyPath}";
            _keys.RemoveWhere(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            foreach (var k in _store.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                _store.Remove(k);
            }
        }

        public void BroadcastSettingsChanged() => BroadcastCount++;
        public void RestartExplorer() => ExplorerRestartCount++;

        private static string Key(RegistryHiveType hive, string path, string name) => $"{hive}|{path}|{name}";
    }

    private sealed class FakeServiceControlService : IServiceControlService
    {
        private readonly Dictionary<string, ServiceStartupMode> _services = new(StringComparer.OrdinalIgnoreCase);
        public int WriteCount { get; private set; }

        public void Seed(string name, ServiceStartupMode mode) => _services[name] = mode;

        public ServiceStartupMode? GetStartupMode(string serviceName) =>
            _services.TryGetValue(serviceName, out var mode) ? mode : null;

        public void SetStartupMode(string serviceName, ServiceStartupMode mode, bool stopIfRunning = true)
        {
            WriteCount++;
            _services[serviceName] = mode;
        }
    }

    private sealed class FakePowerConfigService : IPowerConfigService
    {
        public bool HibernateEnabled { get; set; } = true;
        public int ApplyCount { get; private set; }

        public Task<ActionSnapshot> CaptureSnapshotAsync(PowerActionType actionType, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ActionSnapshot
            {
                Kind = TweakActionKind.PowerConfig,
                PowerAction = actionType,
                PreviousHibernateEnabled = HibernateEnabled
            });

        public Task<string> ApplyAsync(PowerActionType actionType, AppSettings settings, CancellationToken cancellationToken = default)
        {
            ApplyCount++;
            if (actionType == PowerActionType.DisableHibernation) HibernateEnabled = false;
            if (actionType == PowerActionType.EnableHibernation) HibernateEnabled = true;
            return Task.FromResult(actionType.ToString());
        }

        public Task RestoreAsync(ActionSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            if (snapshot.PreviousHibernateEnabled.HasValue)
            {
                HibernateEnabled = snapshot.PreviousHibernateEnabled.Value;
            }
            return Task.CompletedTask;
        }

        public Task ApplyLaptopPowerModeAsync(bool onAcPower, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> IsHibernateEnabledAsync(CancellationToken cancellationToken = default) => Task.FromResult(HibernateEnabled);
    }

    private sealed class FakeRestorePointService : IRestorePointService
    {
        public int CallCount { get; private set; }
        public Task<RestorePointResult> CreateRestorePointAsync(string description, CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(new RestorePointResult(true, description));
        }
    }

    private sealed class FakeTempCleanupService : ITempCleanupService
    {
        public Task<TempCleanupResult> CleanAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new TempCleanupResult(10, 1, 25.5));
    }

    private sealed class FakeBackupStore : IBackupStore
    {
        private BackupHistoryFile _file = new();
        public BackupHistoryFile Load() => _file;
        public void Save(BackupHistoryFile history) => _file = history;
        public void AppendRecord(TweakChangeRecord record) => _file.Records.Add(record);
    }
}
