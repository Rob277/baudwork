using Baudwork.Core.Modes;

namespace Baudwork.Core.Data;

public sealed record AdifMode(string Mode, string? Submode = null);

/// <summary>
/// One entry in the mode catalogue. <see cref="NativeId"/> points at a working
/// modem in <c>ModeRegistry</c>; entries without one are catalogued and must not
/// claim to transmit.
/// </summary>
public sealed record ModeInfo(
    string Id,
    string Name,
    ModeFamily Family,
    string Summary,
    int Bandwidth,
    double Baud,
    int OffsetHz,
    string? NativeId,
    double? SlotSeconds,
    AdifMode Adif,
    string? Note = null);

public sealed record ModeTotals(
    int Total,
    int Data,
    int Picture,
    int NativeTotal,
    int NativeData,
    int NativePicture);

/// <summary>
/// The single source of truth for the mode catalogue. Counts are derived here
/// and nowhere else, matching <c>MODE_TOTALS</c> in the TypeScript app.
/// </summary>
public static class ModeCatalog
{
    private static readonly ModeInfo[] Entries = Build();
    private static readonly Dictionary<string, ModeInfo> Index =
        Entries.ToDictionary(m => m.Id, StringComparer.Ordinal);

    public static IReadOnlyList<ModeInfo> Infos => Entries;

    public static IReadOnlyList<ModeInfo> NativeInfos =>
        Entries.Where(HasNative).ToArray();

    public static ModeTotals Totals => new(
        Total: Entries.Length,
        Data: Entries.Count(m => m.Family != ModeFamily.Picture),
        Picture: Entries.Count(m => m.Family == ModeFamily.Picture),
        NativeTotal: Entries.Count(HasNative),
        NativeData: Entries.Count(m => HasNative(m) && m.Family != ModeFamily.Picture),
        NativePicture: Entries.Count(m => HasNative(m) && m.Family == ModeFamily.Picture));

    private static bool HasNative(ModeInfo info) =>
        info.NativeId is not null && ModeRegistry.TryGet(info.NativeId, out _);

    public static ModeInfo ById(string id)
        => Index.TryGetValue(id, out var info) ? info : Index["psk31"];

    public static bool TryGet(string id, out ModeInfo info)
        => Index.TryGetValue(id, out info!);

    public static IReadOnlyList<ModeInfo> InFamily(ModeFamily family)
        => Entries.Where(m => m.Family == family).ToArray();

    /// <summary>True only when the catalogue entry has a registered modem.</summary>
    public static bool CanTransmit(ModeInfo info) => HasNative(info);

    public static ModeAvailability Availability(ModeInfo info)
    {
        if (HasNative(info)) return ModeAvailability.Native;
        if (info.Family == ModeFamily.Rx) return ModeAvailability.Rx;
        if (info.Family == ModeFamily.Modern) return ModeAvailability.External;
        return ModeAvailability.Catalog;
    }

    private static ModeInfo M(
        string id,
        string name,
        ModeFamily family,
        string summary,
        int bandwidth,
        double baud,
        string adifMode,
        string? nativeId = null,
        string? submode = null,
        int offsetHz = 0,
        double? slotSeconds = null,
        string? note = null)
        => new(id, name, family, summary, bandwidth, baud, offsetHz, nativeId, slotSeconds,
            new AdifMode(adifMode, submode), note);

    private static ModeInfo[] Build() =>
    [
        /* ---------------------------------------------------------- WSJT-X -- */
        M("ft8", "FT8", ModeFamily.Wsjtx,
            "15 s slots, 8-FSK, LDPC; the busiest mode on HF",
            50, 6.25, "FT8", nativeId: "ft8", slotSeconds: 15),
        M("ft4", "FT4", ModeFamily.Wsjtx,
            "7.5 s slots for contest-rate exchanges",
            83, 20.83, "FT4", nativeId: "ft4", slotSeconds: 7.5),
        M("jt65", "JT65", ModeFamily.Wsjtx,
            "60 s EME and weak-signal exchanges, 65-tone FSK",
            177, 2.69, "JT65", slotSeconds: 60, note: "No modem in this build."),
        M("jt9", "JT9", ModeFamily.Wsjtx,
            "Narrow 60 s mode, about 16 Hz wide",
            16, 1.46, "JT9", slotSeconds: 60, note: "No modem in this build."),
        M("jt4", "JT4", ModeFamily.Wsjtx,
            "60 s tropospheric scatter with deep FEC",
            120, 4.375, "JT4", slotSeconds: 60),
        M("q65", "Q65", ModeFamily.Wsjtx,
            "QRA64-derived mode for EME and ionoscatter",
            60, 2.5, "Q65", slotSeconds: 60),
        M("msk144", "MSK144", ModeFamily.Wsjtx,
            "15 s meteor-scatter MSK with hard framing",
            4000, 2000, "MSK144", slotSeconds: 15),
        M("wspr", "WSPR", ModeFamily.Wsjtx,
            "2-minute 4-FSK beacons for propagation mapping",
            6, 1.46, "WSPR", slotSeconds: 120),
        M("fst4", "FST4", ModeFamily.Wsjtx,
            "Flexible-length weak-signal mode, 15–300 s periods",
            30, 0.33, "FST4", slotSeconds: 15),
        M("fst4w", "FST4W", ModeFamily.Wsjtx,
            "WSPR-compatible beacons on the FST4 waveform",
            30, 0.33, "FST4W", slotSeconds: 120),
        M("jtty", "JTTY", ModeFamily.Wsjtx,
            "RTTY-style keyboard mode with no fixed time slots",
            60, 45.45, "JTTY", note: "New in 2025–26; not in this build yet."),

        /* --------------------------------------------------------- JS8Call -- */
        M("js8", "JS8Call", ModeFamily.Chat,
            "Keyboard chat over the FT8 waveform, 15 s turns",
            50, 6.25, "JS8", slotSeconds: 15,
            note: "Needs the JS8Call protocol layer; no modem in this build."),

        /* ------------------------------------------------------------ VarAC -- */
        M("varac", "VarAC", ModeFamily.Modern,
            "Winlink-style HF chat over the VARA modem",
            2300, 0, "VARAC",
            note: "VARA is a licensed closed modem, so VarAC needs an external modem."),

        /* ----------------------------------------------------- Receive only -- */
        M("wefax", "WEFAX", ModeFamily.Rx,
            "Weather chart facsimile from shore stations, 120 LPM",
            1500, 0, "FAX",
            note: "Receive only. The facsimile decoder is not in this build."),
        M("echo", "Echo", ModeFamily.Rx,
            "Lunar echo reception on the WSJT-X Echo waveform",
            60, 0, "ECHO", note: "Receive only; no decoder in this build."),

        /* --------------------------------------------------------- Keyboard -- */
        M("cw", "CW", ModeFamily.Keyboard,
            "Morse keying with adaptive speed detection",
            150, 22, "CW", nativeId: "cw"),
        M("rtty45", "RTTY 45", ModeFamily.Keyboard,
            "ITA2 Baudot RTTY at 45.45 Bd, 170 Hz shift",
            340, 45.45, "RTTY", nativeId: "rtty45"),
        M("rtty75", "RTTY 75", ModeFamily.Keyboard,
            "Contest RTTY at 75 Bd, 170 Hz shift",
            340, 75, "RTTY", nativeId: "rtty75"),
        M("rtty45w", "RTTY 45 (wide)", ModeFamily.Keyboard,
            "RTTY with a 425 Hz shift for noisy paths",
            850, 45.45, "RTTY", nativeId: "rtty45w"),
        M("psk31", "PSK31", ModeFamily.Keyboard,
            "Differential BPSK with Varicode",
            81, 31.25, "PSK", nativeId: "psk31", submode: "PSK31"),
        M("psk63", "PSK63", ModeFamily.Keyboard,
            "Double-speed PSK31, same Varicode",
            163, 62.5, "PSK", nativeId: "psk63", submode: "PSK63"),
        M("psk125", "PSK125", ModeFamily.Keyboard,
            "PSK at 125 Bd for contest exchanges",
            325, 125, "PSK", nativeId: "psk125", submode: "PSK125"),
        M("psk250", "PSK250", ModeFamily.Keyboard,
            "Fast PSK, needs a clean path",
            650, 250, "PSK", nativeId: "psk250", submode: "PSK250"),
        M("psk500", "PSK500", ModeFamily.Keyboard,
            "PSK at 500 Bd, short-range only",
            1300, 500, "PSK", nativeId: "psk500", submode: "PSK500"),
        M("psk1000", "PSK1000", ModeFamily.Keyboard,
            "PSK at 1000 Bd, wide and fast",
            2600, 1000, "PSK", nativeId: "psk1000", submode: "PSK1000"),
        M("qpsk31", "QPSK31", ModeFamily.Keyboard,
            "Quadrature PSK: twice the bits per symbol",
            62, 31.25, "QPSK", note: "No QPSK modem in this build."),
        M("qpsk63", "QPSK63", ModeFamily.Keyboard,
            "Quadrature PSK at 62.5 Bd", 124, 62.5, "QPSK"),
        M("qpsk125", "QPSK125", ModeFamily.Keyboard,
            "Quadrature PSK at 125 Bd", 248, 125, "QPSK"),
        M("qpsk250", "QPSK250", ModeFamily.Keyboard,
            "Quadrature PSK at 250 Bd", 500, 250, "QPSK"),
        M("qpsk500", "QPSK500", ModeFamily.Keyboard,
            "Quadrature PSK at 500 Bd", 1000, 500, "QPSK"),
        M("psk31fec", "PSK31-FEC", ModeFamily.Keyboard,
            "PSK31 with the K=7 convolutional FEC layer",
            81, 31.25, "PSK", submode: "PSK31FEC"),
        M("psk63fec", "PSK63-FEC", ModeFamily.Keyboard,
            "PSK63 with convolutional FEC",
            163, 62.5, "PSK", submode: "PSK63FEC"),
        M("psk125fec", "PSK125-FEC", ModeFamily.Keyboard,
            "PSK125 with convolutional FEC",
            325, 125, "PSK", submode: "PSK125FEC"),
        M("psk31r", "PSK31-R", ModeFamily.Keyboard,
            "Reed-Solomon protected PSK31",
            81, 31.25, "PSK", submode: "PSK31R"),
        M("psk63r", "PSK63-R", ModeFamily.Keyboard,
            "Reed-Solomon protected PSK63",
            163, 62.5, "PSK", submode: "PSK63R"),
        M("8psk125", "8PSK125", ModeFamily.Keyboard,
            "8-phase PSK with a trellis layer",
            248, 125, "PSK", submode: "8PSK125"),
        M("8psk250", "8PSK250", ModeFamily.Keyboard,
            "8PSK at 250 Bd", 500, 250, "PSK", submode: "8PSK250"),
        M("8psk500", "8PSK500", ModeFamily.Keyboard,
            "8PSK at 500 Bd", 1000, 500, "PSK", submode: "8PSK500"),
        M("8psk1000", "8PSK1000", ModeFamily.Keyboard,
            "8PSK at 1000 Bd", 2000, 1000, "PSK", submode: "8PSK1000"),
        M("dominoex4", "DominoEX 4", ModeFamily.Keyboard,
            "Incremental FSK, 4 Bd, no sync word needed",
            66, 4, "DOMINOEX", submode: "DOMINOEX4"),
        M("dominoex8", "DominoEX 8", ModeFamily.Keyboard,
            "Incremental FSK at 8 Bd",
            130, 8, "DOMINOEX", submode: "DOMINOEX8"),
        M("dominoex11", "DominoEX 11", ModeFamily.Keyboard,
            "The everyday DominoEX speed, 18 tones",
            262, 10.77, "DOMINOEX", submode: "DOMINOEX11"),
        M("dominoex16", "DominoEX 16", ModeFamily.Keyboard,
            "DominoEX with a wider tone set",
            380, 15.63, "DOMINOEX", submode: "DOMINOEX16"),
        M("dominoex22", "DominoEX 22", ModeFamily.Keyboard,
            "Fastest DominoEX, for a quiet band",
            524, 21.53, "DOMINOEX", submode: "DOMINOEX22"),
        M("mfsk16", "MFSK16", ModeFamily.Keyboard,
            "16-tone MFSK with deep interleaving",
            316, 15.63, "MFSK", submode: "MFSK16", note: "No MFSK modem in this build."),
        M("mfsk32", "MFSK32", ModeFamily.Keyboard,
            "Fast MFSK for good conditions",
            630, 31.25, "MFSK", submode: "MFSK32"),
        M("mt63_500", "MT63-500", ModeFamily.Keyboard,
            "64-tone OFDM, 5 s interleave, very robust",
            500, 10, "MT63", submode: "MT63-500", note: "No MT63 modem in this build."),
        M("mt63_1k", "MT63-1K", ModeFamily.Keyboard,
            "Wide MT63 for traffic nets",
            1000, 20, "MT63", submode: "MT63-1K"),
        M("mt63_2k", "MT63-2K", ModeFamily.Keyboard,
            "The widest MT63 at 2 kHz",
            2000, 40, "MT63", submode: "MT63-2K"),
        M("olivia4_125", "Olivia 4/125", ModeFamily.Keyboard,
            "4 tones, 125 Hz, Walsh FEC",
            125, 31.25, "OLIVIA", nativeId: "olivia4_125", submode: "OLIVIA 4/125"),
        M("olivia8_250", "Olivia 8/250", ModeFamily.Keyboard,
            "8 tones, 250 Hz, Walsh FEC",
            250, 31.25, "OLIVIA", nativeId: "olivia8_250", submode: "OLIVIA 8/250"),
        M("olivia8_500", "Olivia 8/500", ModeFamily.Keyboard,
            "8 tones over 500 Hz, quick and sturdy",
            500, 62.5, "OLIVIA", nativeId: "olivia8_500", submode: "OLIVIA 8/500"),
        M("olivia16_500", "Olivia 16/500", ModeFamily.Keyboard,
            "16 tones, 500 Hz; the classic Olivia",
            500, 31.25, "OLIVIA", nativeId: "olivia16_500", submode: "OLIVIA 16/500"),
        M("olivia16_1000", "Olivia 16/1000", ModeFamily.Keyboard,
            "16 tones over 1 kHz, more speed",
            1000, 62.5, "OLIVIA", nativeId: "olivia16_1000", submode: "OLIVIA 16/1000"),
        M("olivia32_1000", "Olivia 32/1000", ModeFamily.Keyboard,
            "32 tones over 1 kHz, the fast format",
            1000, 31.25, "OLIVIA", nativeId: "olivia32_1000", submode: "OLIVIA 32/1000"),
        M("thor8", "THOR 8", ModeFamily.Keyboard,
            "DominoEX modulation with heavier FEC",
            200, 8, "THOR", submode: "THOR8"),
        M("thor16", "THOR 16", ModeFamily.Keyboard,
            "THOR at 16 Bd", 420, 16, "THOR", submode: "THOR16"),
        M("thor22", "THOR 22", ModeFamily.Keyboard,
            "THOR at 22 Bd", 524, 22, "THOR", submode: "THOR22"),
        M("throb1", "Throb 1", ModeFamily.Keyboard,
            "Pulse-based MFSK, 1 Bd, extremely narrow",
            90, 1, "THROB"),
        M("throbx2", "ThrobX 2", ModeFamily.Keyboard,
            "Throb with dual pulses and a sync tone",
            120, 2, "THROBX"),
        M("hell80", "Feld Hell 80", ModeFamily.Hell,
            "5x7 glyphs keyed at 80 Bd, readable by eye",
            245, 80, "HELL", nativeId: "hell80", submode: "HELL80"),
        M("hell", "Feld Hell 122", ModeFamily.Hell,
            "The standard 122.5 Bd Feld Hell",
            294, 122.5, "HELL", nativeId: "hell", submode: "HELL122"),
        M("hell245", "Feld Hell 245", ModeFamily.Hell,
            "Fast Hell for strong signals",
            588, 245, "HELL", nativeId: "hell245", submode: "HELL245"),
        M("fsq", "FSQ", ModeFamily.Keyboard,
            "Fast simple QSO: directed, off-grid text with no turnaround",
            200, 2, "FSQ", note: "No FSQ modem in this build."),
        M("ifkp", "IFKP", ModeFamily.Keyboard,
            "Feld Hell's keyboard cousin, with FEC and pictures",
            300, 122.5, "IFKP", note: "No IFKP modem in this build."),

        /* ----------------------------------------------------------- Picture -- */
        M("robot36", "Robot 36", ModeFamily.Picture,
            "12 s SSTV frame, Y/C colour",
            1200, 0, "SSTV", nativeId: "robot36",
            note: "Picture mode, outside the data-mode list; kept because the modem works."),
        M("robot72", "Robot 72", ModeFamily.Picture,
            "24 s SSTV frame, Y/C colour",
            1200, 0, "SSTV", nativeId: "robot72"),
        M("martin1", "Martin 1", ModeFamily.Picture,
            "114 s SSTV frame, G-B-R", 1200, 0, "SSTV", nativeId: "martin1"),
        M("martin2", "Martin 2", ModeFamily.Picture,
            "58 s SSTV frame, G-B-R", 1200, 0, "SSTV", nativeId: "martin2"),
        M("scottie1", "Scottie 1", ModeFamily.Picture,
            "110 s SSTV frame, G-B-R", 1200, 0, "SSTV", nativeId: "scottie1"),
        M("scottie2", "Scottie 2", ModeFamily.Picture,
            "71 s SSTV frame, G-B-R", 1200, 0, "SSTV", nativeId: "scottie2"),
        M("scottiedx", "Scottie DX", ModeFamily.Picture,
            "269 s SSTV frame, G-B-R", 1200, 0, "SSTV", nativeId: "scottiedx"),
        M("pd90", "PD90", ModeFamily.Picture,
            "93 s PD frame, Y/C colour", 1200, 0, "SSTV", nativeId: "pd90"),
        M("pd120", "PD120", ModeFamily.Picture,
            "127 s PD frame, Y/C colour", 1200, 0, "SSTV", nativeId: "pd120"),
        M("pd180", "PD180", ModeFamily.Picture,
            "186 s PD frame, Y/C colour", 1200, 0, "SSTV", nativeId: "pd180"),
    ];
}
