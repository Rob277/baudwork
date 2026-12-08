namespace Baudwork.Core.Dsp;

/// <summary>Snapshot of a capture stream's continuity.</summary>
public sealed record CaptureHealthSnapshot(
    long Blocks,
    long Samples,
    int Gaps,
    DateTimeOffset? LastBlockAt,
    TimeSpan? LastGap)
{
    public static readonly CaptureHealthSnapshot Empty = new(0, 0, 0, null, null);
}

/// <summary>
/// Tracks capture blocks and detects gaps that would leave holes in the modem
/// receive buffer. One late block can be a scheduler hiccup; repeated gaps are
/// worth showing to the operator before they are blamed on the receiver.
/// </summary>
public sealed class CaptureHealth
{
    private readonly object _gate = new();
    private long _blocks;
    private long _samples;
    private int _gaps;
    private DateTimeOffset? _lastBlockAt;
    private TimeSpan? _lastGap;

    public void Reset()
    {
        lock (_gate)
        {
            _blocks = 0;
            _samples = 0;
            _gaps = 0;
            _lastBlockAt = null;
            _lastGap = null;
        }
    }

    /// <summary>Record one captured block. Frames is the number of frames per channel.</summary>
    public void Record(int frames, int sampleRate, DateTimeOffset at)
    {
        if (frames <= 0 || sampleRate <= 0) return;

        lock (_gate)
        {
            if (_lastBlockAt is { } last)
            {
                var expected = TimeSpan.FromSeconds(frames / (double)sampleRate);
                var gap = at - last;
                if (gap > TimeSpan.FromMilliseconds(expected.TotalMilliseconds * 3 + 150))
                {
                    _gaps++;
                    _lastGap = gap;
                }
            }

            _blocks++;
            _samples += frames;
            _lastBlockAt = at;
        }
    }

    public CaptureHealthSnapshot Snapshot()
    {
        lock (_gate)
            return new CaptureHealthSnapshot(_blocks, _samples, _gaps, _lastBlockAt, _lastGap);
    }
}
