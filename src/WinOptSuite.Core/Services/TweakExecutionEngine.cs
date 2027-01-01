using WinOptSuite.Core.Interfaces;
using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Services;

public sealed record ExecutionLogEntry(DateTime TimestampUtc, string Message, bool IsWarning = false, bool IsError = false);

public sealed record ApplyBatchResult(string BatchId, bool DryRun, int AppliedCount, int SkippedCount, int FailedCount, RestorePointResult? RestorePoint);

public sealed record RevertResult(int RevertedCount, int FailedCount);

public sealed class TweakExecutionEngine
{
    private readonly IRegistryService _registry;
    private readonly IServiceControlService _services;
    private readonly IPowerConfigService _power;
    private readonly IRestorePointService _restorePoints;
    private readonly ITempCleanupService _tempCleanup;
    private readonly IBackupStore _backupStore;
    private readonly ILocalizationService _loc;

    public TweakExecutionEngine(
        IRegistryService registry,
        IServiceControlService services,
        IPowerConfigService power,
        IRestorePointService restorePoints,
        ITempCleanupService tempCleanup,
        IBackupStore backupStore,
        ILocalizationService localization)
    {
        _registry = registry;
        _services = services;
        _power = power;
        _restorePoints = restorePoints;
        _tempCleanup = tempCleanup;
        _backupStore = backupStore;
        _loc = localization;
    }

    public async Task<ApplyBatchResult> ApplyAsync(
        OptimizationMode mode,
        IReadOnlyList<TweakDefinition> selectedTweaks,
        AppSettings settings,
        bool dryRun,
        IProgress<ExecutionLogEntry>? progress = null,
        CancellationToken cancellationToken = default)
    {
        string batchId = Guid.NewGuid().ToString("N")[..12];
        int applied = 0, skipped = 0, failed = 0;
        RestorePointResult? restoreResult = null;
        bool registryUiTouched = false;
        bool needsExplorerRestart = false;

        if (selectedTweaks.Count == 0)
        {
            progress?.Report(new ExecutionLogEntry(DateTime.UtcNow, _loc.T("log.no_tweaks_selected"), IsWarning: true));
            return new ApplyBatchResult(batchId, dryRun, 0, 0, 0, null);
        }

        if (dryRun)
        {
            progress?.Report(new ExecutionLogEntry(DateTime.UtcNow, _loc.T("log.dry_run_start", batchId)));
        }
        else
        {
            progress?.Report(new ExecutionLogEntry(DateTime.UtcNow, _loc.T("log.apply_start", mode, batchId)));
            if (settings.CreateRestorePointBeforeApply)
            {
                progress?.Report(new ExecutionLogEntry(DateTime.UtcNow, _loc.T("log.creating_restore_point")));
                restoreResult = await _restorePoints.CreateRestorePointAsync(
                    $"WinOptSuite ({mode}) {DateTime.Now:yyyy-MM-dd HH:mm}",
                    cancellationToken);

                if (restoreResult.Succeeded)
                {
                    progress?.Report(new ExecutionLogEntry(DateTime.UtcNow, _loc.T("log.restore_point_ok", restoreResult.Message)));
                }
                else
                {
                    progress?.Report(new ExecutionLogEntry(DateTime.UtcNow, _loc.T("log.restore_point_warn", restoreResult.Message), IsWarning: true));
                }
            }
        }

        foreach (var tweak in selectedTweaks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string tweakTitle = _loc.T(tweak.TitleKey);

            if (dryRun)
            {
                foreach (var action in tweak.Actions)
                {
                    progress?.Report(new ExecutionLogEntry(
                        DateTime.UtcNow,
                        $"[DRY-RUN] {tweakTitle}: {DescribeAction(action)}"));
                }
                applied++;
                continue;
            }

            try
            {
                var snapshots = new List<ActionSnapshot>();
                var summaryParts = new List<string>();

                foreach (var action in tweak.Actions)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    switch (action.Kind)
                    {
                        case TweakActionKind.RegistrySet:
                        {
                            var prev = _registry.ReadValue(action.Hive, action.KeyPath, action.ValueName);
                            snapshots.Add(new ActionSnapshot
                            {
                                Kind = TweakActionKind.RegistrySet,
                                Hive = action.Hive,
                                KeyPath = action.KeyPath,
                                ValueName = action.ValueName,
                                ExistedBefore = prev.Exists,
                                PreviousKind = prev.Exists ? prev.Kind : null,
                                PreviousDWordValue = prev.DWordValue,
                                PreviousStringValue = prev.StringValue,
                                PreviousQWordValue = prev.QWordValue,
                                PreviousBinaryBase64 = prev.BinaryValue is not null ? Convert.ToBase64String(prev.BinaryValue) : null,
                                Detail = DescribeAction(action)
                            });

                            _registry.WriteValue(
                                action.Hive,
                                action.KeyPath,
                                action.ValueName,
                                action.ValueKind,
                                dwordValue: action.DWordValue,
                                stringValue: action.StringValue);

                            if (tweak.Category == TweakCategory.VisualUx)
                            {
                                registryUiTouched = true;
                            }

                            summaryParts.Add($"{action.ValueName}={(action.ValueKind == RegistryKind.String ? action.StringValue : action.DWordValue)}");
                            break;
                        }

                        case TweakActionKind.RegistrySubkeyCreate:
                        {
                            bool keyExisted = _registry.SubKeyExists(action.Hive, action.KeyPath);
                            var prev = _registry.ReadValue(action.Hive, action.KeyPath, action.ValueName);
                            snapshots.Add(new ActionSnapshot
                            {
                                Kind = TweakActionKind.RegistrySubkeyCreate,
                                Hive = action.Hive,
                                KeyPath = action.KeyPath,
                                ValueName = action.ValueName,
                                KeyExistedBefore = keyExisted,
                                DeleteTreeOnRevertPath = action.DeleteTreeOnRevertPath ?? action.KeyPath,
                                ExistedBefore = prev.Exists,
                                PreviousKind = prev.Exists ? prev.Kind : null,
                                PreviousStringValue = prev.StringValue,
                                Detail = DescribeAction(action)
                            });

                            _registry.WriteValue(
                                action.Hive,
                                action.KeyPath,
                                action.ValueName,
                                RegistryKind.String,
                                stringValue: action.StringValue ?? "");

                            summaryParts.Add($"SubkeyCreated:{action.KeyPath}");
                            break;
                        }

                        case TweakActionKind.ServiceStartup:
                        {
                            var prevMode = _services.GetStartupMode(action.ServiceName);
                            if (prevMode is null)
                            {
                                summaryParts.Add($"{action.ServiceName} (missing)");
                                skipped++;
                                continue;
                            }

                            snapshots.Add(new ActionSnapshot
                            {
                                Kind = TweakActionKind.ServiceStartup,
                                ServiceName = action.ServiceName,
                                PreviousServiceStart = prevMode,
                                Detail = $"{action.ServiceName}: {prevMode} -> {action.StartupMode}"
                            });

                            _services.SetStartupMode(action.ServiceName, action.StartupMode, action.StopIfRunning);
                            summaryParts.Add($"{action.ServiceName}->{action.StartupMode}");
                            break;
                        }

                        case TweakActionKind.PowerConfig:
                        {
                            var snapshot = await _power.CaptureSnapshotAsync(action.PowerAction, cancellationToken);
                            var detail = await _power.ApplyAsync(action.PowerAction, settings, cancellationToken);
                            snapshot.Detail = detail;
                            snapshots.Add(snapshot);
                            summaryParts.Add(detail);
                            break;
                        }

                        case TweakActionKind.TempCleanup:
                        {
                            var cleanResult = await _tempCleanup.CleanAsync(cancellationToken);
                            summaryParts.Add(_loc.T("log.temp_cleaned", cleanResult.DeletedFiles, cleanResult.FreedMb.ToString("F1"), cleanResult.SkippedFiles));
                            break;
                        }
                    }
                }

                if (tweak.RequiresExplorerRestart)
                {
                    needsExplorerRestart = true;
                }

                if (snapshots.Count > 0 || !tweak.Reversible)
                {
                    var record = new TweakChangeRecord
                    {
                        BatchId = batchId,
                        TimestampUtc = DateTime.UtcNow,
                        Mode = mode,
                        TweakId = tweak.Id,
                        TitleKey = tweak.TitleKey,
                        Summary = string.Join("; ", summaryParts),
                        Reversible = tweak.Reversible && snapshots.Count > 0,
                        RequiresExplorerRestart = tweak.RequiresExplorerRestart,
                        ActionSnapshots = snapshots
                    };
                    _backupStore.AppendRecord(record);
                }

                progress?.Report(new ExecutionLogEntry(DateTime.UtcNow, _loc.T("log.tweak_applied", tweakTitle, string.Join("; ", summaryParts))));
                applied++;
            }
            catch (Exception ex)
            {
                failed++;
                progress?.Report(new ExecutionLogEntry(DateTime.UtcNow, _loc.T("log.tweak_failed", tweakTitle, ex.Message), IsError: true));
            }
        }

        if (!dryRun && registryUiTouched)
        {
            _registry.BroadcastSettingsChanged();
        }

        if (!dryRun && needsExplorerRestart)
        {
            _registry.RestartExplorer();
            progress?.Report(new ExecutionLogEntry(DateTime.UtcNow, _loc.T("log.explorer_restarted")));
        }

        progress?.Report(new ExecutionLogEntry(DateTime.UtcNow, _loc.T("log.apply_done", applied, skipped, failed)));
        return new ApplyBatchResult(batchId, dryRun, applied, skipped, failed, restoreResult);
    }

    public async Task<RevertResult> RevertRecordAsync(
        string recordId,
        IProgress<ExecutionLogEntry>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var history = _backupStore.Load();
        var record = history.Records.FirstOrDefault(r => r.RecordId == recordId);
        if (record is null || record.IsReverted || !record.Reversible)
        {
            return new RevertResult(0, 0);
        }

        var result = await RevertSingleInternalAsync(record, progress, cancellationToken);
        if (result.FailedCount == 0)
        {
            record.IsReverted = true;
            record.RevertedAtUtc = DateTime.UtcNow;
            _backupStore.Save(history);
        }

        if (result.RevertedCount > 0)
        {
            _registry.BroadcastSettingsChanged();
            if (record.RequiresExplorerRestart)
            {
                _registry.RestartExplorer();
                progress?.Report(new ExecutionLogEntry(DateTime.UtcNow, _loc.T("log.explorer_restarted")));
            }
        }

        return result;
    }

    public async Task<RevertResult> RevertBatchAsync(
        string batchId,
        IProgress<ExecutionLogEntry>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var history = _backupStore.Load();
        var records = history.Records
            .Where(r => r.BatchId == batchId && !r.IsReverted && r.Reversible)
            .OrderByDescending(r => r.TimestampUtc)
            .ToList();

        int reverted = 0, failed = 0;
        bool needsExplorerRestart = false;
        foreach (var record in records)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var single = await RevertSingleInternalAsync(record, progress, cancellationToken);
            reverted += single.RevertedCount;
            failed += single.FailedCount;
            if (single.FailedCount == 0)
            {
                record.IsReverted = true;
                record.RevertedAtUtc = DateTime.UtcNow;
                if (record.RequiresExplorerRestart)
                {
                    needsExplorerRestart = true;
                }
            }
        }

        _backupStore.Save(history);
        if (reverted > 0)
        {
            _registry.BroadcastSettingsChanged();
            if (needsExplorerRestart)
            {
                _registry.RestartExplorer();
                progress?.Report(new ExecutionLogEntry(DateTime.UtcNow, _loc.T("log.explorer_restarted")));
            }
        }

        progress?.Report(new ExecutionLogEntry(DateTime.UtcNow, _loc.T("log.revert_done", reverted, failed)));
        return new RevertResult(reverted, failed);
    }

    private async Task<RevertResult> RevertSingleInternalAsync(
        TweakChangeRecord record,
        IProgress<ExecutionLogEntry>? progress,
        CancellationToken cancellationToken)
    {
        int reverted = 0, failed = 0;
        string title = _loc.T(record.TitleKey);

        for (int i = record.ActionSnapshots.Count - 1; i >= 0; i--)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var snap = record.ActionSnapshots[i];

            try
            {
                switch (snap.Kind)
                {
                    case TweakActionKind.RegistrySet:
                        if (!snap.ExistedBefore)
                        {
                            _registry.DeleteValue(snap.Hive, snap.KeyPath, snap.ValueName);
                        }
                        else
                        {
                            byte[]? bin = snap.PreviousBinaryBase64 is not null
                                ? Convert.FromBase64String(snap.PreviousBinaryBase64)
                                : null;
                            _registry.WriteValue(
                                snap.Hive,
                                snap.KeyPath,
                                snap.ValueName,
                                snap.PreviousKind ?? RegistryKind.DWord,
                                dwordValue: snap.PreviousDWordValue,
                                stringValue: snap.PreviousStringValue,
                                qwordValue: snap.PreviousQWordValue,
                                binaryValue: bin);
                        }
                        break;

                    case TweakActionKind.RegistrySubkeyCreate:
                        if (!snap.KeyExistedBefore)
                        {
                            _registry.DeleteSubKeyTree(snap.Hive, snap.DeleteTreeOnRevertPath ?? snap.KeyPath);
                        }
                        else if (snap.ExistedBefore)
                        {
                            _registry.WriteValue(
                                snap.Hive,
                                snap.KeyPath,
                                snap.ValueName,
                                snap.PreviousKind ?? RegistryKind.String,
                                stringValue: snap.PreviousStringValue ?? "");
                        }
                        break;

                    case TweakActionKind.ServiceStartup:
                        if (snap.PreviousServiceStart.HasValue)
                        {
                            _services.SetStartupMode(snap.ServiceName, snap.PreviousServiceStart.Value, stopIfRunning: false);
                        }
                        break;

                    case TweakActionKind.PowerConfig:
                        await _power.RestoreAsync(snap, cancellationToken);
                        break;
                }

                reverted++;
            }
            catch (Exception ex)
            {
                failed++;
                progress?.Report(new ExecutionLogEntry(DateTime.UtcNow, _loc.T("log.revert_failed", title, ex.Message), IsError: true));
            }
        }

        if (failed == 0)
        {
            progress?.Report(new ExecutionLogEntry(DateTime.UtcNow, _loc.T("log.revert_ok", title)));
        }

        return new RevertResult(reverted, failed);
    }

    private static string DescribeAction(TweakActionSpec action) => action.Kind switch
    {
        TweakActionKind.RegistrySet => $"{action.Hive}\\{action.KeyPath}\\{action.ValueName} = {(action.ValueKind == RegistryKind.String ? action.StringValue : action.DWordValue)}",
        TweakActionKind.RegistrySubkeyCreate => $"CreateKey {action.Hive}\\{action.KeyPath} (Default)=\"{action.StringValue ?? ""}\"",
        TweakActionKind.ServiceStartup => $"Service {action.ServiceName} -> {action.StartupMode}",
        TweakActionKind.PowerConfig => $"Power {action.PowerAction}",
        TweakActionKind.TempCleanup => "Clean %TEMP% & Windows\\Temp",
        _ => action.Kind.ToString()
    };
}
