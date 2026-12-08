using Baudwork.Core.Dx;
using Xunit;

namespace Baudwork.Core.Tests;

public class DxSpotParserTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 12, 34, 0, TimeSpan.Zero);

    [Fact]
    public void Parses_a_standard_dx_spider_line()
    {
        var ok = DxSpotParser.TryParse(
            "DX de K1ABC:     14074.0  W1XYZ       FT8  -12 dB  1234Z", out var spot, Now);

        Assert.True(ok);
        Assert.Equal("K1ABC", spot.Spotter);
        Assert.Equal("W1XYZ", spot.Call);
        Assert.Equal(14_074_000, spot.FreqHz);
        Assert.Contains("FT8", spot.Comment);
        Assert.Equal("20m", spot.Band);
        Assert.Equal("ft8", spot.ModeId);
        Assert.Equal(Now, spot.At);
    }

    [Theory]
    [InlineData("DX de W3LPL: 7005.0 DL1ABC CW up 1 1201Z", "dl1abc")]
    [InlineData("dx de ve3abc: 21074 w1xyz ft8 0100z", "w1xyz")]
    [InlineData("DX de K1ABC-#: 14074.0 W1XYZ FT8 1234Z", "w1xyz")]
    public void Parses_case_and_ham_radio_calls(string line, string call)
    {
        Assert.True(DxSpotParser.TryParse(line, out var spot, Now));
        Assert.Equal(call.ToUpperInvariant(), spot.Call);
        Assert.Equal(2026, spot.At.Year);
    }

    [Theory]
    [InlineData("Hello and welcome to the cluster")]
    [InlineData("WWV de WWV: 18 10 120 2026 1234Z")]
    [InlineData("DX de K1ABC: not-a-frequency W1XYZ 1234Z")]
    [InlineData("")]
    public void Ignores_non_spot_traffic(string line)
        => Assert.False(DxSpotParser.TryParse(line, out _, Now));

    [Fact]
    public void A_spot_time_after_midnight_uses_the_previous_utc_day()
    {
        var justAfterMidnight = new DateTimeOffset(2026, 12, 6, 0, 5, 0, TimeSpan.Zero);
        Assert.True(DxSpotParser.TryParse("DX de K1ABC: 14074.0 W1XYZ FT8 2359Z", out var spot, justAfterMidnight));
        Assert.Equal(new DateTimeOffset(2026, 12, 5, 23, 59, 0, TimeSpan.Zero), spot.At);
    }
}
