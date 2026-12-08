using Baudwork.App.Services;
using Baudwork.Core.Modes;
using Xunit;

namespace Baudwork.App.Tests;

/// <summary>
/// Proves the modem round trip the bench test cannot cover without a radio:
/// text encoded to transmit audio, resampled to a card rate and back, then
/// decoded as if it had come off the receive path.
/// </summary>
public class AudioRoundTripTests
{
    [Theory]
    [InlineData("CW", "PARIS", "cw")]
    [InlineData("RTTY", "CQ CQ DE N0CALL K", "rtty45")]
    [InlineData("PSK31", "CQ CQ DE N0CALL K", "psk31")]
    public void Modem_audio_survives_resampling_to_a_card_rate(string label, string message, string modemId)
    {
        Assert.True(ModeRegistry.TryGet(modemId, out var modem), $"{label} modem is missing.");
        var values = ModeParamValues.Defaults(modem!);
        var samples = modem!.Encode(message, values);
        Assert.NotEmpty(samples);

        // Simulate the card: 12 kHz modem rate up to 48 kHz and back, which is
        // exactly the path the transmit and capture engines use.
        var up = Baudwork.Core.Dsp.Resampler.Resample(samples, AudioEngine.ModemRate, 48_000);
        var position = 0.0;
        var back = Baudwork.Core.Dsp.Resampler.Downsample(up, 48_000, AudioEngine.ModemRate, ref position);

        var decoded = modem.Decode(back, values);
        Assert.True(decoded.Text.Length > 0, $"{label} produced no copy after resampling.");
        var expected = message.Replace(" ", "").ToUpperInvariant();
        var got = decoded.Text.Replace(" ", "").ToUpperInvariant();
        Assert.True(got.Contains(expected) || expected.Contains(got),
            $"{label}: expected '{expected}' but decoded '{got}'.");
    }

    [Fact]
    public void Bench_report_names_the_build_and_the_configured_paths()
    {
        var state = PersistedState.Fresh();
        state.Prefs.Callsign = "N0CALL";
        state.Rig.Ptt = Baudwork.Core.Radio.PttMethod.Rts;
        state.Audio.InputLevel = 42;
        using var vm = new WorkbenchViewModel(state);

        var report = Diagnostics.BuildReport(vm);

        Assert.Contains(Diagnostics.AppVersion, report);
        Assert.Contains("N0CALL", report);
        Assert.Contains("RTS", report);
        Assert.Contains("in 42%", report);
        Assert.Contains("Test PTT (2 s)", report);
        Assert.Contains("## Bench results", report);
    }
}
