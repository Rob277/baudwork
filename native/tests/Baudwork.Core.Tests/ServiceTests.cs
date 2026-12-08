using System.Globalization;
using Baudwork.Core.Data;
using Baudwork.Core.Dsp;
using Baudwork.Core.Log;
using Baudwork.Core.Radio;
using Xunit;

namespace Baudwork.Core.Tests;

public class FrequencyTests
{
    [Theory]
    [InlineData(14_074_000, "14.074.000")]
    [InlineData(7_047_500, "7.047.500")]
    [InlineData(500_000, "0.500.000")]
    [InlineData(50_313_000, "50.313.000")]
    public void Formats_grouped_kHz(long hz, string expected)
        => Assert.Equal(expected, Frequency.FormatHz(hz));

    [Theory]
    [InlineData("14.074.000", 14_074_000)]
    [InlineData("14.074", 14_074_000)]
    [InlineData("14074", 14_074_000)]
    [InlineData("14074000", 14_074_000)]
    [InlineData("7.0475 MHz", 7_047_500)]
    [InlineData("14074 kHz", 14_074_000)]
    public void Parses_the_forms_an_operator_types(string input, double expected)
        => Assert.Equal(expected, Frequency.ParseHz(input));

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-14074")]
    public void Rejects_nonsense(string input)
        => Assert.Null(Frequency.ParseHz(input));

    [Fact]
    public void Centre_and_dial_are_inverse()
    {
        Assert.Equal(14_072_000, Frequency.DisplayHz(14_070_000, 2000, VfoMode.Center));
        Assert.Equal(14_070_000, Frequency.DialFromDisplay(14_072_000, 2000, VfoMode.Center));
        Assert.Equal(14_070_000, Frequency.DisplayHz(14_070_000, 2000, VfoMode.Dial));
    }
}

public class BandPlanTests
{
    [Fact]
    public void Calls_land_where_the_modes_live()
    {
        Assert.Equal(14_074_000, BandPlan.CallingFrequency("ft8", "20m"));
        Assert.Equal(7_074_000, BandPlan.CallingFrequency("ft8", "40m"));
        Assert.Equal(14_070_000, BandPlan.CallingFrequency("psk31", "20m"));
        Assert.Equal(14_060_000, BandPlan.CallingFrequency("cw", "20m"));
        Assert.Equal(14_063_000, BandPlan.CallingFrequency("hell", "20m"));
    }

    [Fact]
    public void Missing_band_uses_the_modes_lower_third()
    {
        var hz = BandPlan.CallingFrequency("ft8", "6m");
        Assert.Equal(50_313_000, hz);
        var fallback = BandPlan.CallingFrequency("psk31", "6m");
        Assert.InRange(fallback, 50_000_000, 54_000_000);
    }

    [Fact]
    public void Finds_the_band_for_a_frequency()
    {
        Assert.Equal("20m", BandPlan.ForFreq(14_074_000)?.Id);
        Assert.Equal("160m", BandPlan.ForFreq(1_900_000)?.Id);
        Assert.Null(BandPlan.ForFreq(100_000));
    }
}

public class AdifTests
{
    private static Qso Sample() => new()
    {
        Id = "qso-1",
        Call = "K1ABC",
        ModeId = "psk31",
        Band = "20m",
        FreqHz = 14_070_000,
        Date = new DateTimeOffset(2026, 12, 6, 12, 34, 56, TimeSpan.Zero),
        RstSent = "599",
        RstRcvd = "579",
        Name = "Alex",
        Qth = "Seattle",
        Grid = "CN87",
        Notes = "First contact <test>",
        TxPower = "25",
    };

    [Fact]
    public void Writes_the_expected_ADIF_fields()
    {
        var text = Adif.ToAdif([Sample()], "N0CALL");
        Assert.Contains("<call:5>K1ABC", text);
        Assert.Contains("<qso_date:8>20261206", text);
        Assert.Contains("<time_on:6>123456", text);
        Assert.Contains("<band:3>20M", text);
        Assert.Contains("<freq:8>14.07000", text);
        Assert.Contains("<mode:3>PSK", text);
        Assert.Contains("<submode:5>PSK31", text);
        Assert.Contains("<notes:20>First contact <test>", text);
        Assert.Contains("<station_callsign:6>N0CALL", text);
    }

    [Fact]
    public void Round_trips_the_log_fields()
    {
        var source = Sample();
        var imported = Adif.FromAdif(Adif.ToAdif([source], "N0CALL"));

        Assert.Equal(0, imported.Skipped);
        var q = Assert.Single(imported.Qsos);
        Assert.Equal("K1ABC", q.Call);
        Assert.Equal("psk31", q.ModeId);
        Assert.Equal("20m", q.Band);
        Assert.Equal(14_070_000, q.FreqHz);
        Assert.Equal(source.Date, q.Date);
        Assert.Equal("599", q.RstSent);
        Assert.Equal("579", q.RstRcvd);
        Assert.Equal("Alex", q.Name);
        Assert.Equal("CN87", q.Grid);
        Assert.Equal("First contact <test>", q.Notes);
    }

    [Fact]
    public void Skips_records_without_a_callsign()
    {
        var result = Adif.FromAdif("<mode:3>PSK<eor><call:5>K1ABC<eor>");
        Assert.Single(result.Qsos);
        Assert.Equal(1, result.Skipped);
    }

    [Fact]
    public void Maps_unknown_modes_and_infers_band_from_frequency()
    {
        var result = Adif.FromAdif(
            "<call:5>W1AW<mode:7>OLIVIA<freq:8>14.07200<qso_date:8>20260101<eor>");
        var q = Assert.Single(result.Qsos);
        Assert.Equal("psk31", q.ModeId);
        Assert.Equal("20m", q.Band);
        Assert.Equal(14_072_000, q.FreqHz);
    }
}

public class FftTests
{
    [Fact]
    public void A_tone_lands_in_the_matching_bin()
    {
        const int rate = 12_000;
        const int size = 2048;
        var samples = new float[size];
        for (var i = 0; i < samples.Length; i++)
            samples[i] = (float)(0.9 * Math.Sin(2 * Math.PI * 1000 * i / rate));

        var bins = Fft.MagnitudeDb(samples, size);
        var (hz, db) = Fft.Peak(bins, rate, 100, 3000);
        Assert.InRange(hz, 990, 1010);
        Assert.True(db > -10, $"peak {db:F1} dB");
    }

    [Fact]
    public void Silence_is_quiet_and_snr_stays_sane()
    {
        var bins = Fft.MagnitudeDb(new float[2048], 2048);
        Assert.All(bins, db => Assert.True(db <= -100));
        Assert.Equal(0, Fft.SnrDb(bins, 12_000));
    }
}

public class CatTests
{
    private static RigSettings Simulated() => RigSettings.Default;

    [Fact]
    public void Kenwood_frequency_command_is_fixed_width()
    {
        Assert.Equal("FA014074000;", CatLink.FrequencyCommand(14_074_000));
        Assert.Equal("FA000000000;", CatLink.FrequencyCommand(-1));
        Assert.Equal(14_074_000, CatLink.ParseFrequencyReply("FA014074000;"));
        Assert.Null(CatLink.ParseFrequencyReply("TX;"));
    }

    [Fact]
    public void Sentences_split_on_semicolons()
        => Assert.Equal(["FA014074000", "TX"], CatLink.Sentences("FA014074000;TX;"));

    [Fact]
    public async Task Simulated_link_accepts_frequency_and_ptt()
    {
        using var link = new CatLink();
        await link.ConnectAsync(Simulated());
        Assert.True(link.IsConnected);
        await link.SetFrequencyAsync(14_074_000);
        await link.SetPttAsync(true, Simulated());
        await link.SetPttAsync(false, Simulated());
        Assert.Contains("Simulated", link.LastMessage);
        await link.DisconnectAsync();
        Assert.False(link.IsConnected);
    }

    [Fact]
    public async Task Rts_without_a_serial_link_fails_instead_of_reporting_success()
    {
        using var link = new CatLink();
        var settings = Simulated() with { Ptt = PttMethod.Rts, Cat = CatProtocol.Kenwood };
        await Assert.ThrowsAsync<InvalidOperationException>(() => link.SetPttAsync(true, settings));
    }

    [Fact]
    public async Task Icom_is_refused_instead_of_sending_garbage()
    {
        using var link = new CatLink();
        var settings = Simulated() with { Cat = CatProtocol.Icom };
        await Assert.ThrowsAsync<NotSupportedException>(() => link.ConnectAsync(settings));
    }
}
