namespace WinOptSuite.Core.Models;

public sealed record AppxCatalogEntry
{
    public string PackageNamePrefix { get; init; } = "";
    public string DisplayNameKey { get; init; } = "";
    public string DescriptionKey { get; init; } = "";
    public string Category { get; init; } = "Consumer";
    public bool RecommendedRemove { get; init; }
}

public sealed record InstalledAppxItem
{
    public AppxCatalogEntry CatalogEntry { get; init; } = new();
    public string PackageFullName { get; init; } = "";
    public string Version { get; init; } = "";
    public bool IsInstalled { get; init; } = true;
}
