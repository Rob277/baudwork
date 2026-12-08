using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Baudwork.Core.Data;

namespace Baudwork.Core.Log;

/// <summary>
/// Minimal ADIF 3 reader/writer. Only the fields this log keeps are written,
/// but the reader accepts any tag and maps the common ones, so another
/// logger's ADIF export imports.
/// </summary>
public static partial class Adif
{
    [GeneratedRegex("<([a-zA-Z_0-9]+)(?::(\\d+)(?::[a-zA-Z])?)?>", RegexOptions.Compiled)]
    private static partial Regex TagPattern();

    private static string Field(string tag, string value)
        => $"<{tag.ToLowerInvariant()}:{value.Length}>{value}";

    private static (string Date, string Time) UtcParts(DateTimeOffset when)
    {
        var utc = when.ToUniversalTime();
        return (utc.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
            utc.ToString("HHmmss", CultureInfo.InvariantCulture));
    }

    public static string ToAdif(IEnumerable<Qso> qsos, string stationCallsign)
    {
        var lines = new List<string>
        {
            "Baudwork HF workbench — ADIF export",
            "<adif_ver:5>3.1.4",
            "<programid:8>BAUDWORK",
            "<eoh>",
            "",
        };

        foreach (var q in qsos)
        {
            var (date, time) = UtcParts(q.Date);
            var (mode, submode) = ModeCatalog.ById(q.ModeId).Adif;
            var band = BandPlan.ById(q.Band).Name.Replace(" ", "").ToUpperInvariant();
            var parts = new List<string>
            {
                Field("call", q.Call.ToUpperInvariant()),
                Field("qso_date", date),
                Field("time_on", time),
                Field("band", band),
                Field("freq", (q.FreqHz / 1_000_000).ToString("F5", CultureInfo.InvariantCulture)),
                Field("mode", mode),
            };
            if (!string.IsNullOrEmpty(submode)) parts.Add(Field("submode", submode));
            if (!string.IsNullOrEmpty(q.RstSent)) parts.Add(Field("rst_sent", q.RstSent));
            if (!string.IsNullOrEmpty(q.RstRcvd)) parts.Add(Field("rst_rcvd", q.RstRcvd));
            if (!string.IsNullOrEmpty(q.Name)) parts.Add(Field("name", q.Name));
            if (!string.IsNullOrEmpty(q.Qth)) parts.Add(Field("qth", q.Qth));
            if (!string.IsNullOrEmpty(q.Grid)) parts.Add(Field("gridsquare", q.Grid));
            if (!string.IsNullOrEmpty(q.Notes)) parts.Add(Field("notes", q.Notes));
            if (!string.IsNullOrEmpty(q.TxPower)) parts.Add(Field("tx_pwr", q.TxPower));
            if (!string.IsNullOrEmpty(stationCallsign)) parts.Add(Field("station_callsign", stationCallsign));
            parts.Add("<eor>");
            lines.Add(string.Join(" ", parts));
        }

        lines.Add("");
        return string.Join("\n", lines);
    }

    private sealed record Tag(string Name, string Value);

    /// <summary>
    /// ADIF has no closing tags: a field is &lt;name:length&gt;value and the next
    /// tag starts exactly length characters after '&gt;'. Walking by declared
    /// length also keeps a value containing '&lt;' from being read as a tag.
    /// </summary>
    private static List<List<Tag>> ReadTags(string text)
    {
        var records = new List<List<Tag>>();
        var current = new List<Tag>();
        var pos = 0;

        while (pos < text.Length)
        {
            var match = TagPattern().Match(text, pos);
            if (!match.Success) break;
            var name = match.Groups[1].Value.ToLowerInvariant();
            pos = match.Index + match.Length;

            if (name == "eor")
            {
                if (current.Count > 0) records.Add(current);
                current = [];
                continue;
            }
            if (name == "eoh") continue;

            var length = match.Groups[2].Success
                ? int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture)
                : 0;
            if (length < 0 || pos + length > text.Length) length = Math.Max(0, text.Length - pos);
            var value = text.Substring(pos, length);
            pos += length;
            current.Add(new Tag(name, value));
        }

        if (current.Count > 0) records.Add(current);
        return records;
    }

    private static readonly Dictionary<string, string> ByAdifMode = new(StringComparer.Ordinal);

    static Adif()
    {
        foreach (var id in new[] { "cw", "rtty45", "psk31", "ft8", "ft4", "js8", "olivia16_500", "hell", "wefax" })
        {
            var adif = ModeCatalog.ById(id).Adif;
            ByAdifMode.TryAdd(adif.Mode.ToLowerInvariant(), id);
        }
    }

    private static (string ModeId, string Band) MatchMode(Dictionary<string, string> tags)
    {
        var rawMode = (tags.GetValueOrDefault("submode") ?? tags.GetValueOrDefault("mode") ?? "")
            .ToLowerInvariant();
        var key = rawMode.Replace(" ", "").Replace("/", "").Replace("-", "");
        var modeId = ByAdifMode.GetValueOrDefault(rawMode, "psk31");

        foreach (var candidate in new[]
                 {
                     "psk31", "psk63", "psk125", "rtty45", "olivia16_500", "cw", "ft8",
                     "ft4", "js8", "hell",
                 })
        {
            var m = ModeCatalog.ById(candidate);
            var label = (m.Adif.Submode ?? m.Adif.Mode).ToLowerInvariant()
                .Replace(" ", "").Replace("/", "").Replace("-", "");
            if (key == label)
            {
                modeId = candidate;
                break;
            }
        }
        if (key == "psk") modeId = "psk31";
        if (key == "rtty") modeId = "rtty45";

        var band = (tags.GetValueOrDefault("band") ?? "").ToLowerInvariant();
        if (band.Length == 0 && tags.TryGetValue("freq", out var freqText) &&
            double.TryParse(freqText, NumberStyles.Float, CultureInfo.InvariantCulture, out var mhz))
        {
            band = BandPlan.ForFreq(mhz * 1_000_000)?.Id ?? "20m";
        }
        return (modeId, band);
    }

    public static AdifImport FromAdif(string text)
    {
        var qsos = new List<Qso>();
        var skipped = 0;

        foreach (var record in ReadTags(text))
        {
            var tags = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var tag in record) tags[tag.Name] = tag.Value;

            var call = (tags.GetValueOrDefault("call") ?? "").Trim();
            if (call.Length == 0)
            {
                skipped++;
                continue;
            }

            var dateRaw = tags.GetValueOrDefault("qso_date") ?? "";
            var timeRaw = (tags.GetValueOrDefault("time_on") ?? "000000").PadRight(6, '0');
            var date = DateTimeOffset.UtcNow;
            if (dateRaw.Length == 8 && dateRaw.All(char.IsAsciiDigit))
            {
                try
                {
                    date = new DateTimeOffset(
                        int.Parse(dateRaw[..4], CultureInfo.InvariantCulture),
                        int.Parse(dateRaw[4..6], CultureInfo.InvariantCulture),
                        int.Parse(dateRaw[6..8], CultureInfo.InvariantCulture),
                        int.Parse(timeRaw[..2], CultureInfo.InvariantCulture),
                        int.Parse(timeRaw[2..4], CultureInfo.InvariantCulture),
                        int.Parse(timeRaw[4..6], CultureInfo.InvariantCulture),
                        TimeSpan.Zero);
                }
                catch (ArgumentOutOfRangeException)
                {
                    date = DateTimeOffset.UtcNow;
                }
            }

            var (modeId, band) = MatchMode(tags);
            var freq = tags.TryGetValue("freq", out var freqRaw) &&
                       double.TryParse(freqRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out var mhz)
                ? (long)Math.Round(mhz * 1_000_000)
                : 0;

            qsos.Add(new Qso
            {
                Id = $"imp-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds():x}-{qsos.Count}",
                Call = call.ToUpperInvariant(),
                ModeId = modeId,
                Band = band.Length == 0 ? "20m" : band,
                FreqHz = freq == 0 ? 14_074_000 : freq,
                Date = date,
                RstSent = tags.GetValueOrDefault("rst_sent") ?? "",
                RstRcvd = tags.GetValueOrDefault("rst_rcvd") ?? "",
                Name = tags.GetValueOrDefault("name"),
                Qth = tags.GetValueOrDefault("qth"),
                Grid = tags.GetValueOrDefault("gridsquare"),
                Notes = tags.GetValueOrDefault("notes"),
                TxPower = tags.GetValueOrDefault("tx_pwr"),
            });
        }

        return new AdifImport(qsos, skipped);
    }

    public static string BandFor(Qso qso) => BandPlan.ById(qso.Band).Name;
}
