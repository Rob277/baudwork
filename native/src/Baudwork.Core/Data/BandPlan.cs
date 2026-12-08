namespace Baudwork.Core.Data;

public sealed record Band(string Id, string Name, long Low, long High);

/// <summary>HF band plan and per-mode calling frequencies, all in Hz.</summary>
public static class BandPlan
{
    public static readonly IReadOnlyList<Band> Bands =
    [
        new("160m", "160 m", 1_800_000, 2_000_000),
        new("80m", "80 m", 3_500_000, 4_000_000),
        new("60m", "60 m", 5_330_500, 5_405_000),
        new("40m", "40 m", 7_000_000, 7_300_000),
        new("30m", "30 m", 10_100_000, 10_150_000),
        new("20m", "20 m", 14_000_000, 14_350_000),
        new("17m", "17 m", 18_068_000, 18_168_000),
        new("15m", "15 m", 21_000_000, 21_450_000),
        new("12m", "12 m", 24_890_000, 24_990_000),
        new("10m", "10 m", 28_000_000, 29_700_000),
        new("6m", "6 m", 50_000_000, 54_000_000),
    ];

    public const string DefaultBand = "20m";

    public static Band ById(string id)
        => Bands.FirstOrDefault(b => b.Id == id) ?? Bands[5];

    public static Band? ForFreq(double hz)
        => Bands.FirstOrDefault(b => hz >= b.Low && hz <= b.High);

    private static readonly Dictionary<string, long> Ft8 = new()
    {
        ["160m"] = 1_840_000, ["80m"] = 3_573_000, ["60m"] = 5_357_000, ["40m"] = 7_074_000,
        ["30m"] = 10_136_000, ["20m"] = 14_074_000, ["17m"] = 18_100_000, ["15m"] = 21_074_000,
        ["12m"] = 24_915_000, ["10m"] = 28_074_000, ["6m"] = 50_313_000,
    };

    private static readonly Dictionary<string, long> Ft4 = new()
    {
        ["80m"] = 3_575_000, ["40m"] = 7_047_500, ["30m"] = 10_140_000, ["20m"] = 14_080_000,
        ["17m"] = 18_104_000, ["15m"] = 21_140_000, ["12m"] = 24_919_000, ["10m"] = 28_180_000,
    };

    private static readonly Dictionary<string, long> Wspr = new()
    {
        ["160m"] = 1_836_600, ["80m"] = 3_568_600, ["60m"] = 5_287_200, ["40m"] = 7_038_600,
        ["30m"] = 10_138_700, ["20m"] = 14_095_600, ["17m"] = 18_104_600,
        ["15m"] = 21_094_600, ["12m"] = 24_924_600, ["10m"] = 28_124_600,
    };

    private static readonly Dictionary<string, long> Js8 = new()
    {
        ["160m"] = 1_842_000, ["80m"] = 3_578_000, ["40m"] = 7_078_000, ["30m"] = 10_130_000,
        ["20m"] = 14_078_000, ["17m"] = 18_078_000, ["15m"] = 21_078_000,
        ["12m"] = 24_922_000, ["10m"] = 28_078_000,
    };

    private static readonly Dictionary<string, long> Rtty = new()
    {
        ["80m"] = 3_580_000, ["40m"] = 7_040_000, ["30m"] = 10_140_000, ["20m"] = 14_080_000,
        ["17m"] = 18_100_000, ["15m"] = 21_080_000, ["12m"] = 24_920_000, ["10m"] = 28_080_000,
    };

    private static readonly Dictionary<string, long> Psk = new()
    {
        ["160m"] = 1_838_000, ["80m"] = 3_580_000, ["40m"] = 7_035_000, ["30m"] = 10_140_000,
        ["20m"] = 14_070_000, ["17m"] = 18_100_000, ["15m"] = 21_070_000,
        ["12m"] = 24_920_000, ["10m"] = 28_120_000, ["6m"] = 50_290_000,
    };

    private static readonly Dictionary<string, long> Cw = new()
    {
        ["160m"] = 1_820_000, ["80m"] = 3_560_000, ["40m"] = 7_030_000, ["30m"] = 10_110_000,
        ["20m"] = 14_060_000, ["17m"] = 18_080_000, ["15m"] = 21_060_000,
        ["12m"] = 24_910_000, ["10m"] = 28_060_000, ["6m"] = 50_080_000,
    };

    private static readonly Dictionary<string, long> Jt65 = new()
    {
        ["160m"] = 1_838_000, ["80m"] = 3_576_000, ["40m"] = 7_076_000, ["30m"] = 10_138_000,
        ["20m"] = 14_076_000, ["17m"] = 18_102_000, ["15m"] = 21_076_000, ["10m"] = 28_076_000,
    };

    private static readonly Dictionary<string, long> Jt9 = new()
    {
        ["160m"] = 1_838_000, ["80m"] = 3_578_000, ["40m"] = 7_078_000, ["30m"] = 10_140_000,
        ["20m"] = 14_078_000, ["17m"] = 18_104_000, ["15m"] = 21_078_000, ["10m"] = 28_078_000,
    };

    private static readonly Dictionary<string, long> Msk144 = new()
    {
        ["6m"] = 50_280_000, ["4m"] = 70_280_000, ["2m"] = 144_150_000,
    };

    private static readonly Dictionary<string, long> Q65 = new()
    {
        ["6m"] = 50_275_000, ["2m"] = 144_120_000, ["70cm"] = 432_065_000,
    };

    private static readonly Dictionary<string, long> Fst4 = new()
    {
        ["160m"] = 1_836_000, ["80m"] = 3_566_000, ["40m"] = 7_056_000, ["30m"] = 10_132_000,
        ["20m"] = 14_062_000, ["17m"] = 18_096_000, ["15m"] = 21_062_000, ["10m"] = 28_062_000,
    };

    private static readonly Dictionary<string, long> Olivia = new()
    {
        ["80m"] = 3_583_000, ["40m"] = 7_036_000, ["30m"] = 10_141_000, ["20m"] = 14_072_000,
        ["17m"] = 18_100_000, ["15m"] = 21_070_000, ["10m"] = 28_120_000,
    };

    private static readonly Dictionary<string, long> Hell = new()
    {
        ["80m"] = 3_574_000, ["40m"] = 7_040_000, ["30m"] = 10_137_000, ["20m"] = 14_063_000,
        ["15m"] = 21_063_000, ["10m"] = 28_063_000,
    };

    private static readonly Dictionary<string, long> Mfsk = new()
    {
        ["80m"] = 3_580_000, ["40m"] = 7_040_000, ["20m"] = 14_075_000, ["15m"] = 21_075_000,
    };

    private static readonly Dictionary<string, long> Varac = new()
    {
        ["80m"] = 7_105_000, ["40m"] = 7_105_000, ["20m"] = 14_105_000, ["17m"] = 18_105_000,
        ["15m"] = 21_105_000,
    };

    private static readonly Dictionary<string, long> WeFax = new()
    {
        ["80m"] = 3_643_000, ["40m"] = 7_887_000, ["20m"] = 14_783_000,
    };

    private static readonly Dictionary<string, long> Jtty = new()
    {
        ["80m"] = 3_590_000, ["40m"] = 7_050_000, ["20m"] = 14_085_000, ["15m"] = 21_085_000,
    };

    private static readonly Dictionary<string, long> Fsq = new()
    {
        ["80m"] = 3_577_000, ["40m"] = 7_105_000, ["20m"] = 14_105_000,
    };

    private static readonly Dictionary<string, Dictionary<string, long>> Calling = new()
    {
        ["ft8"] = Ft8, ["ft4"] = Ft4, ["wspr"] = Wspr, ["js8"] = Js8, ["jt65"] = Jt65,
        ["jt9"] = Jt9, ["msk144"] = Msk144, ["q65"] = Q65, ["fst4"] = Fst4, ["fst4w"] = Fst4,
        ["rtty45"] = Rtty, ["rtty75"] = Rtty, ["rtty45w"] = Rtty,
        ["psk31"] = Psk, ["psk63"] = Psk, ["psk125"] = Psk, ["psk250"] = Psk,
        ["psk500"] = Psk, ["psk1000"] = Psk, ["qpsk31"] = Psk, ["qpsk63"] = Psk,
        ["qpsk125"] = Psk,
        ["olivia4_125"] = Olivia, ["olivia8_250"] = Olivia, ["olivia8_500"] = Olivia,
        ["olivia16_500"] = Olivia, ["olivia16_1000"] = Olivia, ["olivia32_1000"] = Olivia,
        ["cw"] = Cw, ["hell80"] = Hell, ["hell"] = Hell, ["hell245"] = Hell,
        ["mfsk16"] = Mfsk, ["mfsk32"] = Mfsk, ["varac"] = Varac, ["wefax"] = WeFax,
        ["jtty"] = Jtty, ["fsq"] = Fsq,
    };

    /// <summary>Dial frequency for a mode/band change, falling back inside the band.</summary>
    public static long CallingFrequency(string modeId, string bandId)
    {
        if (Calling.TryGetValue(modeId, out var table))
        {
            if (table.TryGetValue(bandId, out var exact)) return exact;
            var band = ById(bandId);
            return (long)(Math.Round((band.Low + (band.High - band.Low) * 0.25) / 1000) * 1000);
        }
        var fallback = ById(bandId);
        return (long)(Math.Round((fallback.Low + (fallback.High - fallback.Low) * 0.35) / 1000) * 1000);
    }
}
