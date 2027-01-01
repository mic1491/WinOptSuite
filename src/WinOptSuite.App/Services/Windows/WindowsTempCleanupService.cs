using WinOptSuite.Core.Interfaces;

namespace WinOptSuite.App.Services.Windows;

public sealed class WindowsTempCleanupService : ITempCleanupService
{
    public Task<TempCleanupResult> CleanAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                Path.GetTempPath()
            };

            string winTemp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp");
            if (Directory.Exists(winTemp))
            {
                targets.Add(winTemp);
            }

            int deleted = 0;
            int skipped = 0;
            long freedBytes = 0;

            foreach (var root in targets)
            {
                if (!Directory.Exists(root))
                {
                    continue;
                }

                try
                {
                    foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        try
                        {
                            var info = new FileInfo(file);
                            long len = info.Length;
                            info.Delete();
                            freedBytes += len;
                            deleted++;
                        }
                        catch
                        {
                            skipped++;
                        }
                    }

                    foreach (var dir in Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        try
                        {
                            if (!Directory.EnumerateFileSystemEntries(dir).Any())
                            {
                                Directory.Delete(dir, recursive: false);
                            }
                        }
                        catch
                        {
                            // Skip locked/in-use directories.
                        }
                    }
                }
                catch
                {
                    // Skip inaccessible folders (e.g., Windows\Temp without admin).
                }
            }

            return new TempCleanupResult(deleted, skipped, Math.Round(freedBytes / (1024d * 1024d), 2));
        }, cancellationToken);
}
