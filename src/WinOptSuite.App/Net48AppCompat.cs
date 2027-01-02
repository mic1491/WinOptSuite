using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace System.Runtime.CompilerServices
{
    [EditorBrowsable(EditorBrowsableState.Never)]
    internal static class IsExternalInit { }
}

namespace System.Collections.Generic
{
    internal static class Net48CollectionCompatExtensions
    {
        public static void Deconstruct<TKey, TValue>(this KeyValuePair<TKey, TValue> kvp, out TKey key, out TValue value)
        {
            key = kvp.Key;
            value = kvp.Value;
        }
    }
}

namespace System.Diagnostics
{
    internal static class Net48ProcessCompatExtensions
    {
        public static Task WaitForExitAsync(this Process process, CancellationToken cancellationToken = default) =>
            Task.Run(() =>
            {
                while (!process.WaitForExit(100))
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        try { if (!process.HasExited) process.Kill(); } catch { }
                        cancellationToken.ThrowIfCancellationRequested();
                    }
                }
            }, cancellationToken);
    }
}

namespace System.IO
{
    internal static class Net48StreamCompatExtensions
    {
        public static Task<string?> ReadLineAsync(this StreamReader reader, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return reader.ReadLineAsync();
        }

        public static Task<string> ReadToEndAsync(this StreamReader reader, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return reader.ReadToEndAsync();
        }
    }
}

namespace System.Runtime.InteropServices
{
    internal static class NativeLibrary
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string lpFileName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string procName);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FreeLibrary(IntPtr hModule);

        public static bool TryLoad(string libraryPath, out IntPtr handle)
        {
            handle = LoadLibrary(libraryPath);
            return handle != IntPtr.Zero;
        }

        public static bool TryGetExport(IntPtr handle, string name, out IntPtr address)
        {
            address = GetProcAddress(handle, name);
            return address != IntPtr.Zero;
        }

        public static void Free(IntPtr handle)
        {
            if (handle != IntPtr.Zero)
            {
                FreeLibrary(handle);
            }
        }
    }
}
