using Baudwork.Core.Dsp;
using Baudwork.Core.Modes;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Baudwork.App.Services;

public sealed record AudioDeviceInfo(string Id, string Label, bool IsInput)
{
    public override string ToString() => Label;
}

/// <summary>
/// WASAPI audio: exclusive output with a shared fallback, shared capture,
/// resampled to the modem's fixed 12 kHz mono rate. Tools playback can fall back
/// to simulation; a real transmission uses the strict prepare path instead.
/// </summary>
public sealed class AudioEngine : IDisposable
{
    public const int ModemRate = 12_000;
    private const int RingSeconds = 290;

    private readonly object _ringGate = new();
    private readonly float[] _ring = new float[ModemRate * RingSeconds];
    private readonly CaptureHealth _captureHealth = new();
    private int _at;

    private WasapiCapture? _capture;
    private int _captureRate = 48_000;
    private double _capturePosition;

    private WasapiOut? _out;
    private BufferedWaveProvider? _outProvider;
    private System.Threading.Timer? _endTimer;
    private TaskCompletionSource? _playCompletion;
    private DateTime _playStarted;
    private CancellationTokenSource? _simulation;
    private readonly object _playbackGate = new();
    private PreparedPlayback? _preparedPlayback;
    private PreparedPlayback? _activePlayback;
    private volatile float _level;
    private volatile float _outLevel;

    public bool IsListening => _capture is not null;
    public bool IsPlaying => _out is not null || _simulation is not null || _activePlayback is not null;
    public int HardwareRate => _captureRate;
    public CaptureHealthSnapshot CaptureSnapshot => _captureHealth.Snapshot();
    public string? LastError { get; private set; }
    public string OutputMode { get; private set; } = "idle";

    public event Action<string?>? MonitorStopped;

    private static readonly object DeviceCacheGate = new();
    private static IReadOnlyList<AudioDeviceInfo> _deviceCache = Array.Empty<AudioDeviceInfo>();
    private static long _deviceCacheAt;
    private static bool _deviceCacheValid;
    private static readonly TimeSpan DeviceCacheLifetime = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Active capture and render endpoints. Enumerating WASAPI endpoints costs
    /// about a second, so the list is cached: the diagnostics page and the audio
    /// panel both ask for it on every refresh, and doing that uncached stalled
    /// the UI thread. Pass <paramref name="fresh"/> to force a rescan.
    /// </summary>
    public static IReadOnlyList<AudioDeviceInfo> Devices(bool fresh = false)
    {
        lock (DeviceCacheGate)
        {
            if (!fresh && _deviceCacheValid)
            {
                var age = TimeSpan.FromMilliseconds(Environment.TickCount64 - _deviceCacheAt);
                if (age >= TimeSpan.Zero && age < DeviceCacheLifetime) return _deviceCache;
            }
            _deviceCache = EnumerateDevices();
            _deviceCacheAt = Environment.TickCount64;
            _deviceCacheValid = true;
            return _deviceCache;
        }
    }

    private static IReadOnlyList<AudioDeviceInfo> EnumerateDevices()
    {
        var list = new List<AudioDeviceInfo>();
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
                list.Add(new AudioDeviceInfo(device.ID, device.FriendlyName, true));
            foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                list.Add(new AudioDeviceInfo(device.ID, device.FriendlyName, false));
        }
        catch
        {
            // No audio service or no devices.
        }
        return list;
    }

    private static MMDevice CaptureDevice(string id)
    {
        var enumerator = new MMDeviceEnumerator();
        return string.IsNullOrWhiteSpace(id)
            ? enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Multimedia)
            : enumerator.GetDevice(id);
    }

    private static MMDevice RenderDevice(string id)
    {
        var enumerator = new MMDeviceEnumerator();
        return string.IsNullOrWhiteSpace(id)
            ? enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)
            : enumerator.GetDevice(id);
    }

    public void StartMonitor(AudioSettings settings)
    {
        StopMonitor();
        _captureHealth.Reset();
        LastError = null;
        try
        {
            var device = CaptureDevice(settings.InputDevice);
            var capture = new WasapiCapture(device);
            _captureRate = capture.WaveFormat.SampleRate;
            _capturePosition = 0;
            capture.DataAvailable += OnDataAvailable;
            capture.RecordingStopped += OnRecordingStopped;
            _capture = capture;
            capture.StartRecording();
        }
        catch (Exception ex)
        {
            LastError = "The audio input could not be opened: " + ex.Message;
            StopMonitor();
            throw new InvalidOperationException(LastError, ex);
        }
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception is not null) LastError = "The audio input stopped: " + e.Exception.Message;
        var message = LastError;
        _capture = null;
        MonitorStopped?.Invoke(message);
    }

    public void StopMonitor()
    {
        var capture = _capture;
        _capture = null;
        if (capture is not null)
        {
            capture.DataAvailable -= OnDataAvailable;
            capture.RecordingStopped -= OnRecordingStopped;
            try
            {
                capture.StopRecording();
            }
            catch
            {
                // Already stopped.
            }
            capture.Dispose();
        }
        _level = 0;
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        var capture = _capture;
        if (capture is null || e.BytesRecorded == 0) return;
        var format = capture.WaveFormat;
        var channels = Math.Max(1, format.Channels);
        var bytes = Math.Max(1, format.BitsPerSample / 8);
        var frames = e.BytesRecorded / (bytes * channels);
        if (frames <= 0) return;

        var mono = new float[frames];
        for (var i = 0; i < frames; i++)
        {
            var sum = 0f;
            for (var ch = 0; ch < channels; ch++)
                sum += ReadSample(e.Buffer, (i * channels + ch) * bytes, format);
            mono[i] = sum / channels * (float)(_settingsScale);
        }

        var resampled = Resampler.Downsample(mono, _captureRate, ModemRate, ref _capturePosition);
        var sumSq = 0.0;
        var peak = 0.0;
        lock (_ringGate)
        {
            foreach (var value in resampled)
            {
                _ring[_at] = value;
                _at = (_at + 1) % _ring.Length;
                sumSq += value * value;
                peak = Math.Max(peak, Math.Abs(value));
            }
        }
        _level = (float)Math.Min(1, Math.Sqrt(sumSq / Math.Max(1, resampled.Length)) * 7);
        _peak = (float)Math.Min(1, peak);
        _captureHealth.Record(frames, _captureRate, DateTimeOffset.UtcNow);
    }

    private double _settingsScale = 1;
    private float _peak;

    /// <summary>Apply the input trim before the ring; capture restarts with new settings.</summary>
    public void SetInputLevel(double percent) => _settingsScale = Math.Clamp(percent, 0, 100) / 100;

    private static float ReadSample(byte[] buffer, int offset, WaveFormat format)
    {
        if (offset < 0 || offset >= buffer.Length) return 0;
        switch (format.Encoding)
        {
            case WaveFormatEncoding.IeeeFloat when format.BitsPerSample == 32:
                return offset + 4 <= buffer.Length ? BitConverter.ToSingle(buffer, offset) : 0;
            case WaveFormatEncoding.Pcm when format.BitsPerSample == 16:
                return offset + 2 <= buffer.Length ? BitConverter.ToInt16(buffer, offset) / 32768f : 0;
            case WaveFormatEncoding.Pcm when format.BitsPerSample == 24:
                if (offset + 3 > buffer.Length) return 0;
                var value24 = buffer[offset] | (buffer[offset + 1] << 8) | (buffer[offset + 2] << 16);
                if ((value24 & 0x800000) != 0) value24 |= ~0xFFFFFF;
                return value24 / 8388608f;
            case WaveFormatEncoding.Pcm when format.BitsPerSample == 32:
                return offset + 4 <= buffer.Length ? BitConverter.ToInt32(buffer, offset) / 2147483648f : 0;
            default:
                return 0;
        }
    }

    /// <summary>Most recent seconds of 12 kHz audio, oldest first.</summary>
    public float[] Recent(double seconds = 8)
    {
        var wanted = Math.Min(_ring.Length, Math.Max(0, (int)Math.Round(seconds * ModemRate)));
        var output = new float[wanted];
        lock (_ringGate)
        {
            for (var i = 0; i < wanted; i++)
            {
                var index = (_at - wanted + i + _ring.Length * 2) % _ring.Length;
                output[i] = _ring[index];
            }
        }
        return output;
    }

    public float Level => _level;
    public float Peak => _peak;

    public double[] SpectrumDb()
    {
        var recent = Recent(0.35);
        if (recent.Length < 256)
        {
            var padded = new float[2048];
            recent.CopyTo(padded, 0);
            return Fft.MagnitudeDb(padded, 2048);
        }
        return Fft.MagnitudeDb(recent, 2048);
    }

    public int SnrDb()
    {
        var bins = SpectrumDb();
        return (int)Fft.SnrDb(bins, ModemRate);
    }

    public (double Hz, double Db) PeakBin()
        => Fft.Peak(SpectrumDb(), ModemRate);

    /// <summary>
    /// Open the output and buffer a transmission without starting it. Unlike
    /// <see cref="PlayAsync"/>, this never falls back to simulated playback: a
    /// transmit must abort when the real audio output cannot be prepared.
    /// </summary>
    public Task<ITransmitPlayback> PrepareAsync(float[] samples, AudioSettings settings,
        CancellationToken cancellationToken = default)
    {
        StopPlayback();
        cancellationToken.ThrowIfCancellationRequested();
        if (samples.Length == 0) throw new ArgumentException("There is no audio to transmit.", nameof(samples));

        LastError = null;
        WasapiOut? output = null;
        try
        {
            var device = RenderDevice(settings.OutputDevice);
            var mix = device.AudioClient.MixFormat;
            var rate = mix.SampleRate > 0 ? mix.SampleRate : 48_000;
            var channels = Math.Max(1, mix.Channels);
            var format = WaveFormat.CreateIeeeFloatWaveFormat(rate, channels);
            var resampled = Resampler.Resample(samples, ModemRate, rate);
            var gain = Math.Clamp(settings.Drive, 0, 100) / 100.0 *
                       Math.Clamp(settings.OutputLevel, 0, 100) / 100.0;
            var duration = samples.Length / (double)ModemRate;

            var buffer = new BufferedWaveProvider(format)
            {
                BufferDuration = TimeSpan.FromSeconds(Math.Max(2, duration + 2)),
                DiscardOnBufferOverflow = true,
            };
            var bytes = new byte[resampled.Length * channels * sizeof(float)];
            var at = 0;
            foreach (var sample in resampled)
            {
                var value = (float)(sample * gain);
                for (var ch = 0; ch < channels; ch++)
                {
                    BitConverter.TryWriteBytes(bytes.AsSpan(at), value);
                    at += sizeof(float);
                }
            }
            buffer.AddSamples(bytes, 0, bytes.Length);

            string mode;
            try
            {
                output = new WasapiOut(device, AudioClientShareMode.Exclusive, false, 100);
                output.Init(buffer);
                mode = "WASAPI exclusive";
            }
            catch
            {
                output?.Dispose();
                output = new WasapiOut(device, AudioClientShareMode.Shared, false, 100);
                output.Init(buffer);
                mode = "WASAPI shared";
            }

            var playback = new PreparedPlayback(this, output, buffer, mode, TimeSpan.FromSeconds(duration));
            lock (_playbackGate) _preparedPlayback = playback;
            return Task.FromResult<ITransmitPlayback>(playback);
        }
        catch (Exception ex)
        {
            output?.Dispose();
            LastError = "Audio output unavailable: " + ex.Message;
            throw new InvalidOperationException(LastError, ex);
        }
    }

    /// <summary>Play modem audio, returning a task that completes when the buffer drains or Stop is called.</summary>
    public Task PlayAsync(float[] samples, AudioSettings settings)
    {
        StopPlayback();
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _playCompletion = completion;
        _playStarted = DateTime.UtcNow;
        LastError = null;
        if (samples.Length == 0)
        {
            completion.TrySetResult();
            return completion.Task;
        }

        var duration = samples.Length / (double)ModemRate;
        try
        {
            var device = RenderDevice(settings.OutputDevice);
            var mix = device.AudioClient.MixFormat;
            var rate = mix.SampleRate > 0 ? mix.SampleRate : 48_000;
            var channels = Math.Max(1, mix.Channels);
            var format = WaveFormat.CreateIeeeFloatWaveFormat(rate, channels);
            var resampled = Resampler.Resample(samples, ModemRate, rate);
            var gain = Math.Clamp(settings.Drive, 0, 100) / 100.0 *
                       Math.Clamp(settings.OutputLevel, 0, 100) / 100.0;

            var buffer = new BufferedWaveProvider(format)
            {
                BufferDuration = TimeSpan.FromSeconds(Math.Max(2, duration + 2)),
                DiscardOnBufferOverflow = true,
            };
            var bytes = new byte[resampled.Length * channels * sizeof(float)];
            var at = 0;
            foreach (var sample in resampled)
            {
                var value = (float)(sample * gain);
                for (var ch = 0; ch < channels; ch++)
                {
                    BitConverter.TryWriteBytes(bytes.AsSpan(at), value);
                    at += sizeof(float);
                }
            }
            buffer.AddSamples(bytes, 0, bytes.Length);

            WasapiOut? output = null;
            try
            {
                output = new WasapiOut(device, AudioClientShareMode.Exclusive, false, 100);
                output.Init(buffer);
                OutputMode = "WASAPI exclusive";
            }
            catch
            {
                output?.Dispose();
                output = new WasapiOut(device, AudioClientShareMode.Shared, false, 100);
                output.Init(buffer);
                OutputMode = "WASAPI shared";
            }

            output.Play();
            _out = output;
            _outProvider = buffer;
            _outLevel = 0.75f;
            _endTimer = new System.Threading.Timer(CheckPlaybackEnd, null, 80, 50);
        }
        catch (Exception ex)
        {
            LastError = "Audio output unavailable (" + ex.Message + "); using simulated playback.";
            OutputMode = "simulated";
            StartSimulation(duration, completion);
        }
        return completion.Task;
    }

    private void AttachPrepared(PreparedPlayback playback)
    {
        lock (_playbackGate)
        {
            if (ReferenceEquals(_preparedPlayback, playback)) _preparedPlayback = null;
            _activePlayback = playback;
        }
        OutputMode = playback.Mode;
        _outLevel = 0.75f;
    }

    private void DetachPrepared(PreparedPlayback playback)
    {
        lock (_playbackGate)
        {
            if (ReferenceEquals(_preparedPlayback, playback)) _preparedPlayback = null;
            if (ReferenceEquals(_activePlayback, playback)) _activePlayback = null;
        }
        if (!IsPlaying) _outLevel = 0;
    }

    private sealed class PreparedPlayback : ITransmitPlayback
    {
        private readonly AudioEngine _owner;
        private readonly WasapiOut _output;
        private readonly BufferedWaveProvider _provider;
        private readonly TimeSpan _expected;
        private readonly TaskCompletionSource _completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private System.Threading.Timer? _endTimer;
        private DateTime _startedAt;
        private int _started;
        private int _stopped;

        public PreparedPlayback(AudioEngine owner, WasapiOut output, BufferedWaveProvider provider,
            string mode, TimeSpan expected)
        {
            _owner = owner;
            _output = output;
            _provider = provider;
            _expected = expected;
            Mode = mode;
            _output.PlaybackStopped += OnPlaybackStopped;
        }

        public string Mode { get; }
        public Task Completion => _completion.Task;

        public Task StartAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Interlocked.Exchange(ref _started, 1) != 0)
                throw new InvalidOperationException("This transmission has already started.");

            _owner.AttachPrepared(this);
            try
            {
                _startedAt = DateTime.UtcNow;
                _output.Play();
                _endTimer = new System.Threading.Timer(CheckEnd, null, 80, 50);
            }
            catch
            {
                Stop();
                throw;
            }
            return Task.CompletedTask;
        }

        private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
        {
            _endTimer?.Dispose();
            _endTimer = null;
            if (e.Exception is not null) _completion.TrySetException(e.Exception);
            else _completion.TrySetResult();
            _owner.DetachPrepared(this);
        }

        private void CheckEnd(object? state)
        {
            // Keep PTT asserted until the whole sample duration has elapsed.
            // BufferedBytes reaches zero when the renderer consumes the buffer,
            // which can be slightly before the device has played its last block.
            if (_provider.BufferedBytes == 0 &&
                DateTime.UtcNow - _startedAt >= _expected)
                Stop();
        }

        public void Stop()
        {
            if (Interlocked.Exchange(ref _stopped, 1) != 0) return;
            _endTimer?.Dispose();
            _endTimer = null;
            _output.PlaybackStopped -= OnPlaybackStopped;
            _provider.ClearBuffer();
            try { _output.Stop(); } catch { }
            _output.Dispose();
            _completion.TrySetResult();
            _owner.DetachPrepared(this);
        }

        public ValueTask DisposeAsync()
        {
            Stop();
            return ValueTask.CompletedTask;
        }
    }

    private void StartSimulation(double duration, TaskCompletionSource completion)
    {
        var cts = new CancellationTokenSource();
        _simulation = cts;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(Math.Max(0.3, duration)), cts.Token);
            }
            catch (OperationCanceledException)
            {
                // Stopped by the operator.
            }
            finally
            {
                if (ReferenceEquals(_simulation, cts)) _simulation = null;
                _outLevel = 0;
                completion.TrySetResult();
                cts.Dispose();
            }
        }, cts.Token);
    }

    private void CheckPlaybackEnd(object? state)
    {
        if (_outProvider is null || DateTime.UtcNow - _playStarted < TimeSpan.FromMilliseconds(150))
            return;
        if (_outProvider.BufferedBytes > 0) return;
        StopPlayback();
    }

    public void PlayTone(double frequency, double seconds, double level, AudioSettings settings)
    {
        var count = Math.Max(1, (int)(Math.Clamp(seconds, 0.05, 30) * ModemRate));
        var samples = new float[count];
        var ramp = Math.Min(count / 2, (int)(0.02 * ModemRate));
        for (var i = 0; i < count; i++)
        {
            var envelope = Dsp.RampGain(i, count, ramp);
            samples[i] = (float)(Math.Sin(2 * Math.PI * frequency * i / ModemRate) * envelope * level * 0.7);
        }
        _ = PlayAsync(samples, settings);
    }

    public void StopPlayback()
    {
        PreparedPlayback? prepared;
        PreparedPlayback? active;
        lock (_playbackGate)
        {
            prepared = _preparedPlayback;
            active = _activePlayback;
            _preparedPlayback = null;
            _activePlayback = null;
        }
        prepared?.Stop();
        active?.Stop();

        _endTimer?.Dispose();
        _endTimer = null;
        var output = _out;
        _out = null;
        _outProvider = null;
        _outLevel = 0;
        if (output is not null)
        {
            try
            {
                output.Stop();
            }
            catch
            {
                // Already stopped.
            }
            output.Dispose();
        }

        var simulation = _simulation;
        _simulation = null;
        simulation?.Cancel();

        _playCompletion?.TrySetResult();
        _playCompletion = null;
    }

    public float OutputLevel => _outLevel;

    public void Dispose()
    {
        StopMonitor();
        StopPlayback();
    }
}
