namespace WinOptSuite.Core;

public static class CompatMath
{
    public static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);
    public static double Clamp(double value, double min, double max) => value < min ? min : (value > max ? max : value);
    public static long Clamp(long value, long min, long max) => value < min ? min : (value > max ? max : value);
    public static uint Clamp(uint value, uint min, uint max) => value < min ? min : (value > max ? max : value);
}
