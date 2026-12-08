using Baudwork.Core.Modes;
using Xunit;

namespace Baudwork.Core.Tests;

public class TransmitCoordinatorTests
{
    private static readonly DateTimeOffset Twelve = new(2026, 12, 6, 12, 0, 7, TimeSpan.Zero);

    [Fact]
    public async Task Keys_ptt_before_the_boundary_and_starts_audio_at_the_boundary()
    {
        var clock = new FakeClock(Twelve);
        var audio = new FakeAudio(clock);
        var ptt = new FakePtt(clock);
        var result = await new TransmitCoordinator().RunAsync(
            new float[12_000], 15, audio, ptt, clock, TimeSpan.FromSeconds(20));

        var boundary = new DateTimeOffset(2026, 12, 6, 12, 0, 15, TimeSpan.Zero);
        Assert.Equal(TransmitOutcome.Sent, result.Outcome);
        Assert.Equal(Twelve, audio.PreparedAt);
        Assert.Equal(boundary.AddMilliseconds(-300), ptt.KeyedAt);
        Assert.Equal(boundary, audio.Playback.StartedAt);
        Assert.Equal(new[] { true, false }, ptt.Calls);
        Assert.True(audio.Playback.Disposed);
        Assert.Equal(new[] { boundary.AddMilliseconds(-300), boundary }, clock.Delays);
    }

    [Fact]
    public async Task Ptt_failure_aborts_before_audio_starts()
    {
        var clock = new FakeClock(Twelve);
        var audio = new FakeAudio(clock);
        var ptt = new FakePtt(clock) { Succeeds = false };
        var result = await new TransmitCoordinator().RunAsync(
            new float[12_000], 15, audio, ptt, clock, TimeSpan.FromSeconds(20));

        Assert.Equal(TransmitOutcome.PttFailed, result.Outcome);
        Assert.False(audio.Playback.Started);
        Assert.Equal(new[] { true, false }, ptt.Calls);
        Assert.True(audio.Playback.Disposed);
    }

    [Fact]
    public async Task Ptt_exception_aborts_before_audio_starts()
    {
        var clock = new FakeClock(Twelve);
        var audio = new FakeAudio(clock);
        var ptt = new FakePtt(clock) { ThrowOnKey = true };
        var result = await new TransmitCoordinator().RunAsync(
            new float[12_000], 15, audio, ptt, clock, TimeSpan.FromSeconds(20));

        Assert.Equal(TransmitOutcome.PttFailed, result.Outcome);
        Assert.False(audio.Playback.Started);
        Assert.Equal(new[] { true, false }, ptt.Calls);
    }

    [Fact]
    public async Task Ptt_release_failure_is_reported_after_a_successful_transmission()
    {
        var clock = new FakeClock(Twelve);
        var audio = new FakeAudio(clock);
        var ptt = new FakePtt(clock) { FailRelease = true };
        var result = await new TransmitCoordinator().RunAsync(
            new float[12_000], 15, audio, ptt, clock, TimeSpan.FromSeconds(20));

        Assert.Equal(TransmitOutcome.PttReleaseFailed, result.Outcome);
        Assert.Contains("PTT release", result.Message);
        Assert.Equal(new[] { true, false }, ptt.Calls);
        Assert.True(audio.Playback.Disposed);
    }

    [Fact]
    public async Task Failed_transmission_retries_ptt_release_once()
    {
        var clock = new FakeClock(Twelve);
        var audio = new FakeAudio(clock);
        audio.Playback.FailStart = true;
        var ptt = new FakePtt(clock) { ReleaseFailuresRemaining = 1 };
        var result = await new TransmitCoordinator().RunAsync(
            new float[12_000], 15, audio, ptt, clock, TimeSpan.FromSeconds(20));

        Assert.Equal(TransmitOutcome.AudioFailed, result.Outcome);
        Assert.Equal(new[] { true, false, false }, ptt.Calls);
        Assert.True(audio.Playback.Disposed);
    }

    [Fact]
    public async Task Failed_transmission_makes_only_one_ptt_release_retry()
    {
        var clock = new FakeClock(Twelve);
        var audio = new FakeAudio(clock);
        audio.Playback.FailStart = true;
        var ptt = new FakePtt(clock) { ReleaseFailuresRemaining = 2 };
        var result = await new TransmitCoordinator().RunAsync(
            new float[12_000], 15, audio, ptt, clock, TimeSpan.FromSeconds(20));

        Assert.Equal(TransmitOutcome.PttReleaseFailed, result.Outcome);
        Assert.Contains("retry failed", result.Message);
        Assert.Equal(new[] { true, false, false }, ptt.Calls);
        Assert.True(audio.Playback.Disposed);
    }

    [Fact]
    public async Task Ptt_key_failure_also_retries_a_failed_release()
    {
        var clock = new FakeClock(Twelve);
        var audio = new FakeAudio(clock);
        var ptt = new FakePtt(clock) { Succeeds = false, ReleaseFailuresRemaining = 1 };
        var result = await new TransmitCoordinator().RunAsync(
            new float[12_000], 15, audio, ptt, clock, TimeSpan.FromSeconds(20));

        Assert.Equal(TransmitOutcome.PttFailed, result.Outcome);
        Assert.Equal(new[] { true, false, false }, ptt.Calls);
    }

    [Fact]
    public async Task Ptt_release_exception_is_reported()
    {
        var clock = new FakeClock(Twelve);
        var audio = new FakeAudio(clock);
        var ptt = new FakePtt(clock) { ThrowOnRelease = true };
        var result = await new TransmitCoordinator().RunAsync(
            new float[12_000], 15, audio, ptt, clock, TimeSpan.FromSeconds(20));

        Assert.Equal(TransmitOutcome.PttReleaseFailed, result.Outcome);
        Assert.Contains("serial port", result.Message);
    }

    [Fact]
    public async Task Cancellation_after_keying_releases_ptt()
    {
        var clock = new FakeClock(Twelve);
        var audio = new FakeAudio(clock);
        audio.Playback.CompleteOnStart = false;
        using var cts = new CancellationTokenSource();
        var ptt = new FakePtt(clock) { OnKeyed = cts.Cancel };
        var result = await new TransmitCoordinator().RunAsync(
            new float[12_000], 15, audio, ptt, clock, TimeSpan.FromSeconds(20), cts.Token);

        Assert.Equal(TransmitOutcome.Cancelled, result.Outcome);
        Assert.Equal(new[] { true, false }, ptt.Calls);
    }

    [Fact]
    public async Task Audio_prepare_failure_never_touches_ptt()
    {
        var clock = new FakeClock(Twelve);
        var audio = new FakeAudio(clock) { FailPrepare = true };
        var ptt = new FakePtt(clock);
        var result = await new TransmitCoordinator().RunAsync(
            new float[12_000], 15, audio, ptt, clock, TimeSpan.FromSeconds(20));

        Assert.Equal(TransmitOutcome.AudioFailed, result.Outcome);
        Assert.Empty(ptt.Calls);
        Assert.False(audio.Playback.Started);
    }

    [Fact]
    public async Task Audio_start_failure_releases_ptt()
    {
        var clock = new FakeClock(Twelve);
        var audio = new FakeAudio(clock);
        audio.Playback.FailStart = true;
        var ptt = new FakePtt(clock);
        var result = await new TransmitCoordinator().RunAsync(
            new float[12_000], 15, audio, ptt, clock, TimeSpan.FromSeconds(20));

        Assert.Equal(TransmitOutcome.AudioFailed, result.Outcome);
        Assert.Equal(new[] { true, false }, ptt.Calls);
    }

    [Fact]
    public async Task Watchdog_stops_a_playback_that_never_completes()
    {
        var clock = new FakeClock(Twelve);
        var audio = new FakeAudio(clock);
        audio.Playback.CompleteOnStart = false;
        var ptt = new FakePtt(clock);
        var result = await new TransmitCoordinator().RunAsync(
            new float[12_000], 15, audio, ptt, clock, TimeSpan.FromMilliseconds(40));

        Assert.Equal(TransmitOutcome.TimedOut, result.Outcome);
        Assert.True(audio.Playback.Stopped);
        Assert.Equal(new[] { true, false }, ptt.Calls);
    }

    private sealed class FakeClock(DateTimeOffset now) : ITransmitClock
    {
        public DateTimeOffset UtcNow { get; private set; } = now;
        public List<DateTimeOffset> Delays { get; } = [];

        public Task DelayUntilAsync(DateTimeOffset target, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Delays.Add(target);
            if (target > UtcNow) UtcNow = target;
            return Task.CompletedTask;
        }
    }

    private sealed class FakePtt(FakeClock clock) : ITransmitPtt
    {
        public bool Succeeds { get; init; } = true;
        public bool ThrowOnKey { get; init; }
        public Action? OnKeyed { get; init; }
        public bool FailRelease { get; init; }
        public int ReleaseFailuresRemaining { get; set; }
        public bool ThrowOnRelease { get; init; }
        public List<bool> Calls { get; } = [];
        public DateTimeOffset? KeyedAt { get; private set; }

        public Task<bool> SetAsync(bool transmit, CancellationToken cancellationToken)
        {
            Calls.Add(transmit);
            if (transmit)
            {
                KeyedAt = clock.UtcNow;
                OnKeyed?.Invoke();
                if (ThrowOnKey) throw new InvalidOperationException("No PTT line.");
                return Task.FromResult(Succeeds);
            }
            if (ThrowOnRelease) throw new InvalidOperationException("The serial port is gone.");
            if (FailRelease) return Task.FromResult(false);
            if (ReleaseFailuresRemaining <= 0) return Task.FromResult(true);
            ReleaseFailuresRemaining--;
            return Task.FromResult(false);
        }
    }

    private sealed class FakeAudio(FakeClock clock) : ITransmitAudio
    {
        public FakePlayback Playback { get; } = new(clock);
        public bool FailPrepare { get; init; }
        public DateTimeOffset? PreparedAt { get; private set; }

        public Task<ITransmitPlayback> PrepareAsync(float[] samples, CancellationToken cancellationToken)
        {
            if (FailPrepare) throw new InvalidOperationException("No audio device.");
            PreparedAt = clock.UtcNow;
            return Task.FromResult<ITransmitPlayback>(Playback);
        }
    }

    private sealed class FakePlayback(FakeClock clock) : ITransmitPlayback
    {
        private readonly TaskCompletionSource _completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool CompleteOnStart { get; set; } = true;
        public bool FailStart { get; set; }
        public bool Started { get; private set; }
        public bool Stopped { get; private set; }
        public bool Disposed { get; private set; }
        public DateTimeOffset? StartedAt { get; private set; }

        public Task Completion => _completion.Task;

        public Task StartAsync(CancellationToken cancellationToken)
        {
            if (FailStart) throw new InvalidOperationException("Playback failed.");
            Started = true;
            StartedAt = clock.UtcNow;
            if (CompleteOnStart) _completion.TrySetResult();
            return Task.CompletedTask;
        }

        public void Stop()
        {
            Stopped = true;
            _completion.TrySetResult();
        }

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            Stop();
            return ValueTask.CompletedTask;
        }
    }
}
