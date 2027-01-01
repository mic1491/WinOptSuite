namespace WinOptSuite.Core.Services;

/// <summary>
/// Encodes and decodes Windows Explorer StartupApproved 12-byte binary values
/// so startup toggle changes stay synchronized with Task Manager and remain reversible.
/// </summary>
public static class StartupApprovalCodec
{
    public const int EntryLength = 12;

    public static bool IsEnabled(byte[]? raw)
    {
        if (raw is null || raw.Length < 1)
        {
            return true;
        }

        // Windows treats even values (0x00, 0x02, 0x06, 0x08) as Enabled,
        // and odd values (0x01, 0x03) as Disabled.
        return raw[0] % 2 == 0;
    }

    public static byte[] CreateEnabledBytes()
    {
        var bytes = new byte[EntryLength];
        bytes[0] = 0x02;
        return bytes;
    }

    public static byte[] CreateDisabledBytes(DateTime utcNow)
    {
        var bytes = new byte[EntryLength];
        bytes[0] = 0x03;
        long fileTime = utcNow.Kind == DateTimeKind.Utc
            ? utcNow.ToFileTimeUtc()
            : utcNow.ToUniversalTime().ToFileTimeUtc();
        BitConverter.GetBytes(fileTime).CopyTo(bytes, 4);
        return bytes;
    }
}
