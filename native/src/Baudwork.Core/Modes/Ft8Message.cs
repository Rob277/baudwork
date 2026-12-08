using System.Text.RegularExpressions;

namespace Baudwork.Core.Modes;

/// <summary>One decoded message, with the fields needed by the reply/log flow.</summary>
public sealed record DecodeMessage(
    string Text,
    double? TimeSeconds = null,
    int? FrequencyHz = null,
    int? SnrDb = null,
    string? FromCall = null,
    string? ToCall = null,
    string? Grid = null,
    string? Report = null,
    bool IsCq = false,
    bool IsComplete = false,
    DateTimeOffset At = default)
{
    public bool CanReply => !IsComplete && !string.IsNullOrWhiteSpace(FromCall);
    public bool HasCall => !string.IsNullOrWhiteSpace(FromCall);
}

public sealed record QsoReply(string TargetCall, string Text, bool Complete = false);

/// <summary>
/// Parses the decorated lines emitted by the FT8/FT4 decoder and builds the
/// conventional next message. Non-FT8 decode text becomes a plain row with no
/// reply action.
/// </summary>
public static partial class Ft8Message
{
    [GeneratedRegex(@"^\s*(?<time>\d+(?:\.\d+)?)s\s+(?<freq>\d+)\s+Hz\s+(?<snr>[+-]?\d+)\s+dB\s+(?<message>.+)$",
        RegexOptions.Compiled)]
    private static partial Regex DecodeLine();

    [GeneratedRegex(@"^[A-Z]{2}\d{2}(?:[A-Z]{2})?$", RegexOptions.Compiled)]
    private static partial Regex GridPattern();

    [GeneratedRegex(@"^R?[+-]?\d{1,2}$", RegexOptions.Compiled)]
    private static partial Regex ReportPattern();

    public static IReadOnlyList<DecodeMessage> Parse(string decoded, string myCall = "",
        DateTimeOffset at = default)
    {
        if (string.IsNullOrWhiteSpace(decoded)) return [];

        var atUtc = at == default ? DateTimeOffset.UtcNow : at;
        var rows = new List<DecodeMessage>();
        foreach (var raw in decoded.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;

            var match = DecodeLine().Match(line);
            if (!match.Success)
            {
                rows.Add(new DecodeMessage(line, At: atUtc));
                continue;
            }

            var message = match.Groups["message"].Value.Trim();
            var tokens = message.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var calls = tokens.Where(t => !GridPattern().IsMatch(t) && !ReportPattern().IsMatch(t))
                .Where(LooksLikeCall).Take(2).ToList();
            var isCq = tokens.Length > 0 && tokens[0].Equals("CQ", StringComparison.OrdinalIgnoreCase);
            var fromCall = isCq ? calls.FirstOrDefault() : calls.ElementAtOrDefault(1) ?? calls.FirstOrDefault();
            var toCall = isCq ? null : calls.FirstOrDefault();
            var grid = tokens.FirstOrDefault(t => GridPattern().IsMatch(t));
            var report = tokens.FirstOrDefault(t => ReportPattern().IsMatch(t));
            var complete = tokens.Any(t => t is "RR73" or "RRR" or "73");

            rows.Add(new DecodeMessage(
                message,
                double.Parse(match.Groups["time"].Value, System.Globalization.CultureInfo.InvariantCulture),
                int.Parse(match.Groups["freq"].Value, System.Globalization.CultureInfo.InvariantCulture),
                int.Parse(match.Groups["snr"].Value, System.Globalization.CultureInfo.InvariantCulture),
                fromCall,
                toCall,
                grid,
                report,
                isCq,
                complete,
                atUtc));
        }
        return rows;
    }

    public static QsoReply? ReplyTo(DecodeMessage message, string myCall, string myGrid)
    {
        var mine = (myCall ?? "").Trim().ToUpperInvariant();
        var from = (message.FromCall ?? "").Trim().ToUpperInvariant();
        if (mine.Length == 0 || from.Length == 0 || string.Equals(from, mine, StringComparison.Ordinal))
            return null;
        if (message.IsComplete) return null;
        if (!message.IsCq && message.ToCall is { } to &&
            !string.Equals(to, mine, StringComparison.Ordinal))
            return null;

        var grid = (myGrid ?? "").Trim().ToUpperInvariant();
        var first = $"{from} {mine}";

        if (message.IsCq)
            return new QsoReply(from, $"{first} {(grid.Length > 0 ? grid : "-10")}");

        if (message.Report is { } report)
        {
            var value = report.Trim().ToUpperInvariant();
            return value.StartsWith('R')
                ? new QsoReply(from, $"{first} RR73", Complete: true)
                : new QsoReply(from, $"{first} R{value}");
        }

        // A station sent a grid or an addressed message; answer with a report.
        return new QsoReply(from, $"{first} -10");
    }

    private static bool LooksLikeCall(string token)
    {
        if (token.Length < 3 || token is "RR73" or "RRR" or "73") return false;
        if (!token.Any(char.IsDigit) || !token.Any(char.IsLetter)) return false;
        return token.All(c => char.IsLetterOrDigit(c) || c == '/');
    }
}
