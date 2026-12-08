using Baudwork.Core.Modes;
using Xunit;

namespace Baudwork.Core.Tests;

public class SlotClockTests
{
    [Theory]
    [InlineData(0, 15, 15)]
    [InlineData(7, 15, 15)]
    [InlineData(14.8, 15, 30)]
    [InlineData(3, 7.5, 7.5)]
    [InlineData(7.2, 7.5, 15)]
    public void Finds_the_next_utc_boundary(double seconds, double slot, double expectedSeconds)
    {
        var now = new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero).AddSeconds(seconds);
        var expected = new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero).AddSeconds(expectedSeconds);
        Assert.Equal(expected, SlotClock.NextSlot(now, slot));
    }

    [Fact]
    public void Native_modes_match_the_bridge_availability()
    {
        Assert.Equal(Ft8Mode.Available ? 2 : 0, Ft8Mode.All.Count);
    }
}
