namespace WinOptSuite.Core.Models;

public enum StartupLocation
{
    HkcuRun,
    HklmRun,
    HklmRunWow64,
    UserStartupFolder,
    CommonStartupFolder
}

public sealed record StartupItem
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Command { get; init; } = "";
    public StartupLocation Location { get; init; }
    public bool IsEnabled { get; init; } = true;
    public string ApprovedKeyPath { get; init; } = "";
    public string ApprovedValueName { get; init; } = "";
    public bool RequiresAdmin => Location is StartupLocation.HklmRun or StartupLocation.HklmRunWow64 or StartupLocation.CommonStartupFolder;
}
