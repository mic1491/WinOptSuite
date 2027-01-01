namespace WinOptSuite.Core.Interfaces;

public sealed record RestorePointResult(bool Succeeded, string Message);

public interface IRestorePointService
{
    Task<RestorePointResult> CreateRestorePointAsync(string description, CancellationToken cancellationToken = default);
}
