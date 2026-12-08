using System.Globalization;

namespace Baudwork.Core.Radio;

public enum VfoMode
{
    Dial,
    Center,
}

/// <summary>Frequency formatting, parsing and the dial/centre relationship.</summary>
public static class Frequency
{
    /// <summary>14074000 -> "14.074.000", grouped so the kHz part is easy to read.</summary>
    public static string FormatHz(double hz)
    {
        var whole = (long)Math.Max(0, Math.Floor(hz + 0.5));
        var text = whole.ToString(CultureInfo.InvariantCulture).PadLeft(9, '0');
        var mhz = text[..^6].TrimStart('0');
        if (mhz.Length == 0) mhz = "0";
        return $"{mhz}.{text[^6..^3]}.{text[^3..]}";
    }

    public static string FormatMhz(double hz, int digits = 6)
        => (hz / 1_000_000).ToString("F" + digits, CultureInfo.InvariantCulture);

    /// <summary>Accept "14.074.000", "14.074", "14074", "14074000", optional unit suffix.</summary>
    public static double? ParseHz(string input)
    {
        var cleaned = input.Trim().ToLowerInvariant()
            .Replace("mhz", "").Replace("khz", "").Replace("hz", "")
            .Replace(" ", "");
        if (cleaned.Length == 0) return null;

        var parts = cleaned.Split('.');
        if (parts.Length == 3 && parts[0].Length is >= 1 and <= 2 &&
            parts[1].Length == 3 && parts[2].Length is >= 1 and <= 3 &&
            parts.All(p => p.All(char.IsAsciiDigit)))
        {
            var units = parts[2].PadRight(3, '0');
            return double.Parse(parts[0], CultureInfo.InvariantCulture) * 1_000_000 +
                   double.Parse(parts[1], CultureInfo.InvariantCulture) * 1000 +
                   double.Parse(units, CultureInfo.InvariantCulture);
        }

        if (!double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
            !double.IsFinite(value) || value <= 0)
            return null;

        if (cleaned.Contains('.')) return Math.Round(value * 1_000_000);
        if (value >= 1_000_000) return Math.Round(value);
        if (value >= 10_000) return Math.Round(value * 1000);
        return Math.Round(value * 1_000_000);
    }

    /// <summary>The displayed frequency depends on which of the two the operator watches.</summary>
    public static double DisplayHz(double dialHz, int offsetHz, VfoMode vfo)
        => vfo == VfoMode.Center ? dialHz + offsetHz : dialHz;

    /// <summary>What to send to the radio, given whatever the operator typed.</summary>
    public static double DialFromDisplay(double hz, int offsetHz, VfoMode vfo)
        => vfo == VfoMode.Center ? Math.Round(hz - offsetHz) : Math.Round(hz);

    public static string OffsetLabel(int offsetHz)
        => offsetHz == 0 ? "0 Hz" : $"{(offsetHz > 0 ? "+" : "")}{offsetHz} Hz";
}
