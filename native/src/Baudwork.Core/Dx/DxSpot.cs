using Baudwork.Core.Data;

namespace Baudwork.Core.Dx;

/// <summary>A parsed DX cluster spot, before the app turns it into a stored Spot.</summary>
public sealed record DxSpot(
    string Spotter,
    string Call,
    double FreqHz,
    string Comment,
    string Band,
    string ModeId,
    DateTimeOffset At,
    string Raw);

public static class DxSpotParser
{
    private static readonly System.Text.RegularExpressions.Regex SpotLine = new(
        @"^\s*DX\s+de\s+([A-Z0-9/#-]+)\s*:\s*([0-9]+(?:\.[0-9]+)?)\s+([A-Z0-9/-]+)\s*(.*?)\s*(\d{4})Z\s*$",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase |
        System.Text.RegularExpressions.RegexOptions.Compiled);

    private static readonly System.Text.RegularExpressions.Regex SpotWithoutTime = new(
        @"^\s*DX\s+de\s+([A-Z0-9/#-]+)\s*:\s*([0-9]+(?:\.[0-9]+)?)\s+([A-Z0-9/-]+)\s*(.*?)\s*$",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase |
        System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>
    /// Parse the classic DX Spider/AR-Cluster line:
    /// <c>DX de K1ABC:     14074.0  W1XYZ       FT8  -12 dB  1234Z</c>.
    /// Returns false for greeting, WWV and other non-spot traffic.
    /// </summary>
    public static bool TryParse(string? line, out DxSpot spot, DateTimeOffset? now = null)
        => TryParseCore(line, out spot, now ?? DateTimeOffset.UtcNow);

    private static bool TryParseCore(string? line, out DxSpot spot, DateTimeOffset now)
    {
        spot = null!;
        if (string.IsNullOrWhiteSpace(line)) return false;

        var match = SpotLine.Match(line);
        var hasTime = match.Success;
        if (!hasTime) match = SpotWithoutTime.Match(line);
        if (!match.Success) return false;

        var spotter = match.Groups[1].Value.ToUpperInvariant();
        var call = match.Groups[3].Value.TrimEnd(':').ToUpperInvariant();
        if (call.Length is < 3 or > 20) return false;

        if (!double.TryParse(match.Groups[2].Value, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var value) || value <= 0)
            return false;

        // Cluster feeds use MHz. Accept kHz and Hz too so hand-entered lines work.
        var hz = value >= 100_000 ? value : value >= 1_000 ? value * 1_000 : value * 1_000_000;
        var band = BandPlan.ForFreq(hz);
        if (band is null) return false;

        var comment = match.Groups[4].Value.Trim().TrimStart(':').Trim();
        var mode = GuessMode(comment, hz);
        var at = now;
        if (hasTime && int.TryParse(match.Groups[5].Value, out var hhmm) && hhmm is >= 0 and <= 2359)
        {
            var hour = hhmm / 100;
            var minute = hhmm % 100;
            if (hour < 24 && minute < 60)
            {
                at = new DateTimeOffset(now.UtcDateTime.Date.AddHours(hour).AddMinutes(minute), TimeSpan.Zero);
                if (at > now.AddHours(12)) at = at.AddDays(-1);
            }
        }

        spot = new DxSpot(spotter, call, hz, comment, band.Id, mode, at, line.Trim());
        return true;
    }

    private static string GuessMode(string comment, double hz)
    {
        var upper = comment.ToUpperInvariant();
        if (upper.Contains("FT8")) return "ft8";
        if (upper.Contains("FT4")) return "ft4";
        if (upper.Contains("JS8")) return "js8";
        if (upper.Contains("WSPR")) return "wspr";
        if (upper.Contains("RTTY")) return "rtty45";
        if (upper.Contains("OLIVIA")) return "olivia16_500";
        if (upper.Contains("PSK")) return "psk31";
        if (upper.Contains("CW")) return "cw";
        // A cluster spot carries no mode. FT8 is the least misleading default
        // for the digital calling channels this workbench operates on.
        return "ft8";
    }
}
