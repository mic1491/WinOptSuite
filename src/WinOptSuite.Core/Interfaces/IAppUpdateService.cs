using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Interfaces;

public interface IAppUpdateService
{
    Task<UpdateCheckResult> CheckForUpdateAsync(string currentVersion, bool preferStandaloneAsset, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Message)> DownloadVerifyAndStageUpdateAsync(
        UpdateCheckResult update,
        string targetExecutablePath,
        IProgress<UpdateDownloadProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
