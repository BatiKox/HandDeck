using System.Globalization;

namespace HandDeck.App.Services;

/// <summary>Formatowanie wartości (bajty, prędkości, czas) w oknie aplikacji.</summary>
internal static class Fmt
{
    public static string Bytes(long value)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB", "PB"];
        var v = Math.Max(0, (double)value);
        var i = 0;
        while (v >= 1024 && i < units.Length - 1) { v /= 1024; i++; }
        return i == 0 ? $"{(long)v} B" : string.Format(CultureInfo.InvariantCulture, v >= 100 ? "{0:0} {1}" : "{0:0.0} {1}", v, units[i]);
    }

    public static string Rate(double bytesPerSec) => Bytes((long)bytesPerSec) + "/s";

    public static string Minutes(int total) => total >= 60 ? $"{total / 60} h {total % 60} min" : $"{total} min";
}
