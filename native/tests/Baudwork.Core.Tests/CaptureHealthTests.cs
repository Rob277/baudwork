using Baudwork.Core.Dsp;
using Xunit;

namespace Baudwork.Core.Tests;

public class CaptureHealthTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Consecutive_blocks_have_no_gaps()
    {
        var health = new CaptureHealth();
        for (var i = 0; i < 10; i++) health.Record(512, 48_000, Start.AddMilliseconds(i * 10.67));

        var snapshot = health.Snapshot();
        Assert.Equal(10, snapshot.Blocks);
        Assert.Equal(5_120, snapshot.Samples);
        Assert.Equal(0, snapshot.Gaps);
        Assert.Equal(Start.AddMilliseconds(9 * 10.67), snapshot.LastBlockAt);
        Assert.Null(snapshot.LastGap);
    }

    [Fact]
    public void A_long_silence_is_counted_as_one_gap()
    {
        var health = new CaptureHealth();
        health.Record(512, 48_000, Start);
        health.Record(512, 48_000, Start.AddMilliseconds(500));

        var snapshot = health.Snapshot();
        Assert.Equal(1, snapshot.Gaps);
        Assert.Equal(TimeSpan.FromMilliseconds(500), snapshot.LastGap);
    }

    [Fact]
    public void A_slow_but_continuous_block_is_not_a_gap()
    {
        var health = new CaptureHealth();
        health.Record(512, 48_000, Start);
        health.Record(512, 48_000, Start.AddMilliseconds(80));

        Assert.Equal(0, health.Snapshot().Gaps);
    }

    [Fact]
    public void Reset_clears_the_counters()
    {
        var health = new CaptureHealth();
        health.Record(512, 48_000, Start);
        health.Record(512, 48_000, Start.AddMilliseconds(500));
        health.Reset();

        Assert.Equal(CaptureHealthSnapshot.Empty, health.Snapshot());
    }
}
