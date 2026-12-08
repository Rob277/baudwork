namespace Baudwork.Core.Modes;

public enum TransmitOutcome
{
    Sent,
    Cancelled,
    PttFailed,
    PttReleaseFailed,
    AudioFailed,
    TimedOut,
}

public enum TransmitPhase
{
    Preparing,
    Waiting,
    Keyed,
    Transmitting,
}

public sealed record TransmitResult(TransmitOutcome Outcome, string? Message = null);

public interface ITransmitClock
{
    DateTimeOffset UtcNow { get; }
    Task DelayUntilAsync(DateTimeOffset target, CancellationToken cancellationToken);
}

public sealed class SystemTransmitClock : ITransmitClock
{
    public static readonly SystemTransmitClock Instance = new();

    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

    public Task DelayUntilAsync(DateTimeOffset target, CancellationToken cancellationToken)
    {
        var delay = target - UtcNow;
        return delay > TimeSpan.Zero ? Task.Delay(delay, cancellationToken) : Task.CompletedTask;
    }
}

public interface ITransmitPtt
{
    /// <summary>Returns false when the PTT command could not be sent.</summary>
    Task<bool> SetAsync(bool transmit, CancellationToken cancellationToken);
}

public interface ITransmitAudio
{
    /// <summary>Open the output and buffer the audio without starting playback.</summary>
    Task<ITransmitPlayback> PrepareAsync(float[] samples, CancellationToken cancellationToken);
}

public interface ITransmitPlayback : IAsyncDisposable
{
    Task Completion { get; }
    Task StartAsync(CancellationToken cancellationToken);
    void Stop();
}

/// <summary>
/// Runs one transmission: prepare audio, key PTT ahead of the slot, start audio
/// exactly at the boundary, and always release PTT. Any audio or PTT failure
/// aborts before the next step. The watchdog stops playback that outlives its
/// expected duration. A failed release is reported even when the rest of the
/// transmission succeeded. A transmission that ends in failure retries a
/// failed PTT release once.
/// </summary>
public sealed class TransmitCoordinator
{
    public static readonly TimeSpan DefaultPttLead = TimeSpan.FromMilliseconds(300);

    public async Task<TransmitResult> RunAsync(
        float[] samples,
        double? slotSeconds,
        ITransmitAudio audio,
        ITransmitPtt ptt,
        ITransmitClock clock,
        TimeSpan maxDuration,
        CancellationToken cancellationToken = default,
        Action<TransmitPhase>? phase = null,
        TimeSpan? pttLead = null)
    {
        if (samples.Length == 0) throw new ArgumentException("There is no audio to transmit.", nameof(samples));
        if (maxDuration <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(maxDuration));
        if (cancellationToken.IsCancellationRequested) return new TransmitResult(TransmitOutcome.Cancelled);

        var lead = pttLead ?? DefaultPttLead;
        if (lead < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(pttLead));

        ITransmitPlayback? playback = null;
        var pttRequested = false;
        var releaseFailure = "";
        var result = new TransmitResult(TransmitOutcome.AudioFailed,
            "Transmission did not start.");
        try
        {
            result = await RunCoreAsync();
        }
        catch (OperationCanceledException)
        {
            result = new TransmitResult(TransmitOutcome.Cancelled);
        }
        catch (Exception ex)
        {
            result = new TransmitResult(TransmitOutcome.AudioFailed,
                "Transmission aborted: " + ex.Message);
        }
        finally
        {
            if (pttRequested)
            {
                releaseFailure = await ReleasePttAsync();
                if (releaseFailure.Length > 0 && IsTransmissionFailure(result.Outcome))
                {
                    // A failed transmission is exactly when a latched PTT is
                    // most dangerous, so make one deliberate retry.
                    var retry = await ReleasePttAsync();
                    releaseFailure = retry.Length == 0 ? "" : retry + " (retry failed)";
                }
            }
            if (playback is not null)
            {
                try { await playback.DisposeAsync(); }
                catch { /* Audio cleanup is best-effort after the result is known. */ }
            }
        }

        if (releaseFailure.Length > 0)
            return new TransmitResult(TransmitOutcome.PttReleaseFailed,
                "Transmission ended, but " + releaseFailure);
        return result;

        async Task<string> ReleasePttAsync()
        {
            try
            {
                return await ptt.SetAsync(false, CancellationToken.None)
                    ? ""
                    : "PTT release was not acknowledged.";
            }
            catch (Exception ex)
            {
                return "PTT release failed: " + ex.Message;
            }
        }

        static bool IsTransmissionFailure(TransmitOutcome outcome)
            => outcome is TransmitOutcome.PttFailed or TransmitOutcome.AudioFailed or TransmitOutcome.TimedOut;

        async Task<TransmitResult> RunCoreAsync()
        {
            phase?.Invoke(TransmitPhase.Preparing);
            playback = await audio.PrepareAsync(samples, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            DateTimeOffset? start = null;
            if (slotSeconds is { } slot)
            {
                start = SlotClock.NextSlot(clock.UtcNow, slot);
                phase?.Invoke(TransmitPhase.Waiting);
                await clock.DelayUntilAsync(start.Value - lead, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            pttRequested = true;
            bool keyed;
            try
            {
                keyed = await ptt.SetAsync(true, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                return new TransmitResult(TransmitOutcome.PttFailed,
                    "PTT could not be asserted, so transmission was aborted: " + ex.Message);
            }
            if (!keyed)
                return new TransmitResult(TransmitOutcome.PttFailed,
                    "PTT could not be asserted, so transmission was aborted.");
            phase?.Invoke(TransmitPhase.Keyed);

            if (start is { } boundary)
                await clock.DelayUntilAsync(boundary, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            phase?.Invoke(TransmitPhase.Transmitting);
            await playback.StartAsync(cancellationToken);

            var completed = await Task.WhenAny(playback.Completion, Task.Delay(maxDuration, cancellationToken));
            if (!ReferenceEquals(completed, playback.Completion))
            {
                if (cancellationToken.IsCancellationRequested)
                    return new TransmitResult(TransmitOutcome.Cancelled);
                playback.Stop();
                return new TransmitResult(TransmitOutcome.TimedOut,
                    $"Transmission exceeded {maxDuration.TotalSeconds:0.#} s and was stopped.");
            }

            await playback.Completion;
            if (cancellationToken.IsCancellationRequested)
                return new TransmitResult(TransmitOutcome.Cancelled);
            return new TransmitResult(TransmitOutcome.Sent);
        }
    }
}
