namespace Baudwork.Core.Modes;

/// <summary>UTC slot boundaries shared by the timed WSJT-X modes.</summary>
public static class SlotClock
{
    /// <summary>
    /// The next slot boundary strictly ahead of <paramref name="now"/>.
    /// A small guard avoids scheduling a start that would already be late.
    /// </summary>
    public static DateTimeOffset NextSlot(DateTimeOffset now, double slotSeconds, double guardSeconds = 0.5)
    {
        if (!double.IsFinite(slotSeconds) || slotSeconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(slotSeconds));

        var slotTicks = (long)Math.Round(slotSeconds * TimeSpan.TicksPerSecond);
        if (slotTicks <= 0) throw new ArgumentOutOfRangeException(nameof(slotSeconds));
        var guardTicks = (long)Math.Round(Math.Max(0, guardSeconds) * TimeSpan.TicksPerSecond);
        var nowTicks = now.UtcDateTime.Ticks;
        var nextTicks = (nowTicks / slotTicks + 1) * slotTicks;
        if (nextTicks - nowTicks < guardTicks) nextTicks += slotTicks;
        return new DateTimeOffset(nextTicks, TimeSpan.Zero);
    }
}
