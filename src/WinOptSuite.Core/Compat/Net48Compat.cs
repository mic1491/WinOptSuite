#if NET48
using System.Collections.Generic;
using System.ComponentModel;

namespace System.Runtime.CompilerServices
{
    [EditorBrowsable(EditorBrowsableState.Never)]
    internal static class IsExternalInit { }

    internal static class RuntimeHelpersCompat
    {
        public static T[] GetSubArray<T>(T[] array, Range range)
        {
            var (offset, length) = range.GetOffsetAndLength(array.Length);
            var dest = new T[length];
            Array.Copy(array, offset, dest, 0, length);
            return dest;
        }
    }
}

namespace System.Runtime.Versioning
{
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true, Inherited = false)]
    public sealed class SupportedOSPlatformAttribute : Attribute
    {
        public SupportedOSPlatformAttribute(string platformName) => PlatformName = platformName;
        public string PlatformName { get; }
    }
}

namespace System
{
    public readonly struct Index : IEquatable<Index>
    {
        private readonly int _value;
        public Index(int value, bool fromEnd = false) => _value = fromEnd ? ~value : value;
        private Index(int value) => _value = value;
        public static Index Start => new(0);
        public static Index End => new(~0);
        public static Index FromStart(int value) => new(value);
        public static Index FromEnd(int value) => new(~value);
        public int Value => _value < 0 ? ~_value : _value;
        public bool IsFromEnd => _value < 0;
        public int GetOffset(int length) => _value < 0 ? length + _value + 1 : _value;
        public bool Equals(Index other) => _value == other._value;
        public override bool Equals(object? obj) => obj is Index i && _value == i._value;
        public override int GetHashCode() => _value;
        public static implicit operator Index(int value) => FromStart(value);
    }

    public readonly struct Range : IEquatable<Range>
    {
        public Index Start { get; }
        public Index End { get; }
        public Range(Index start, Index end) { Start = start; End = end; }
        public static Range StartAt(Index start) => new(start, Index.End);
        public static Range EndAt(Index end) => new(Index.Start, end);
        public static Range All => new(Index.Start, Index.End);
        public (int Offset, int Length) GetOffsetAndLength(int length)
        {
            int start = Start.GetOffset(length);
            int end = End.GetOffset(length);
            return (start, end - start);
        }
        public bool Equals(Range other) => Start.Equals(other.Start) && End.Equals(other.End);
        public override bool Equals(object? obj) => obj is Range r && Equals(r);
        public override int GetHashCode() => Start.GetHashCode() * 31 + End.GetHashCode();
    }
}

namespace WinOptSuite.Core
{
    public static class Net48Extensions
    {
        public static bool Contains(this string source, string value, StringComparison comparison) =>
            source.IndexOf(value, comparison) >= 0;

        public static string[] Split(this string source, string separator, StringSplitOptions options = StringSplitOptions.None) =>
            source.Split(new[] { separator }, options);

        public static string Replace(this string source, string oldValue, string newValue, StringComparison comparison)
        {
            if (string.IsNullOrEmpty(oldValue)) return source;
            int idx = source.IndexOf(oldValue, comparison);
            if (idx < 0) return source;
            var sb = new System.Text.StringBuilder();
            int prev = 0;
            while (idx >= 0)
            {
                sb.Append(source, prev, idx - prev);
                sb.Append(newValue);
                prev = idx + oldValue.Length;
                idx = source.IndexOf(oldValue, prev, comparison);
            }
            sb.Append(source, prev, source.Length - prev);
            return sb.ToString();
        }

        public static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);
        public static double Clamp(double value, double min, double max) => value < min ? min : (value > max ? max : value);
        public static long Clamp(long value, long min, long max) => value < min ? min : (value > max ? max : value);
    }
}
#endif
