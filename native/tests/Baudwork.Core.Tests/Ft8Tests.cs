using Baudwork.Core.Modes;
using Xunit;

namespace Baudwork.Core.Tests;

public class Ft8Tests
{
    [Theory]
    [InlineData("ft8", "CQ K1ABC FN42")]
    [InlineData("ft4", "CQ K1ABC FN42")]
    public void Encodes_a_full_slot_and_decodes_it(string id, string text)
    {
        var mode = ModeRegistry.ById(id);
        var values = ModeParamValues.Defaults(mode);
        var slot = mode.Encode(text, values);

        Assert.Equal((int)Math.Round((mode.WindowSeconds / 2.0) * 12_000), slot.Length);

        // The audio is exactly one slot beginning on a UTC boundary, which is
        // what the app feeds after aligning Recent(2 * slot) to the clock.
        var result = ((Ft8Mode)mode).DecodeAt(slot, values, DateTime.UtcNow.Date.AddDays(1));
        Assert.Contains(text, result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Aligns_a_full_slot_inside_the_thirty_second_buffer()
    {
        var mode = (Ft8Mode)ModeRegistry.ById("ft8");
        var values = ModeParamValues.Defaults(mode);
        var slot = mode.Encode("CQ K1ABC FN42", values);

        var now = new DateTime(2031, 1, 1, 12, 0, 7, DateTimeKind.Utc).AddTicks(3_000_000);
        var sinceStart = 7.3;
        var audio = new float[30 * 12_000];
        var offset = (int)Math.Round((30 - 15 - sinceStart) * 12_000);
        Assert.InRange(offset, 0, audio.Length - slot.Length);

        Array.Copy(slot, 0, audio, offset, slot.Length);
        var result = mode.DecodeAt(audio, values, now);
        Assert.Contains("CQ K1ABC FN42", result.Text, StringComparison.Ordinal);
    }
}
