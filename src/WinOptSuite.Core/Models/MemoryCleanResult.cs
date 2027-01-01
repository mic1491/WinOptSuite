namespace WinOptSuite.Core.Models;

public enum MemoryCleanTrigger
{
    Manual,
    Scheduled,
    Threshold
}

public sealed record MemoryCleanResult
{
    public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;
    public int BeforeUsedPercent { get; init; }
    public int AfterUsedPercent { get; init; }
    public double FreedMb { get; init; }
    public int ProcessesTrimmed { get; init; }
    public bool StandbyPurged { get; init; }
    public MemoryCleanTrigger TriggerSource { get; init; }
    public string Message { get; init; } = "";
}
