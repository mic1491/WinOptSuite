using WinOptSuite.Core.Models;

namespace WinOptSuite.Core.Interfaces;

public sealed record RegistryValueReadResult
{
    public bool Exists { get; init; }
    public RegistryKind Kind { get; init; }
    public int? DWordValue { get; init; }
    public string? StringValue { get; init; }
    public long? QWordValue { get; init; }
    public byte[]? BinaryValue { get; init; }
}

public interface IRegistryService
{
    bool SubKeyExists(RegistryHiveType hive, string keyPath);
    RegistryValueReadResult ReadValue(RegistryHiveType hive, string keyPath, string valueName);
    void WriteValue(RegistryHiveType hive, string keyPath, string valueName, RegistryKind kind, int? dwordValue = null, string? stringValue = null, long? qwordValue = null, byte[]? binaryValue = null);
    void DeleteValue(RegistryHiveType hive, string keyPath, string valueName);
    void DeleteSubKeyTree(RegistryHiveType hive, string keyPath);
    void BroadcastSettingsChanged();
    void RestartExplorer();
}
