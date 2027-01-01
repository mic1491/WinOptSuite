namespace WinOptSuite.Core.Interfaces;

public sealed record TempCleanupResult(int DeletedFiles, int SkippedFiles, double FreedMb);

public interface ITempCleanupService
{
    Task<TempCleanupResult> CleanAsync(CancellationToken cancellationToken = default);
}
