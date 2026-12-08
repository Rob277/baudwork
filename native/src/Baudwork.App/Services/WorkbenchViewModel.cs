using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Threading;
using Baudwork.Core.Data;
using Baudwork.Core.Log;
using Baudwork.Core.Modes;
using Baudwork.Core.Radio;

namespace Baudwork.App.Services;

public enum Page
{
    Home,
    Modes,
    Operate,
    Log,
    Dx,
    Rig,
    Tools,
    Diagnostics,
    Setup,
}

/// <summary>The whole workbench state and every action a page can take.</summary>
public sealed class WorkbenchViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly DispatcherTimer _meters;
    private readonly DispatcherTimer _decode;
    private readonly System.Threading.Timer _saveTimer;
    private DateTime _lastDecode = DateTime.MinValue;
    private bool _decoding;
    private bool _dirty;

    private Page _page = Page.Home;
    private string? _pendingAnchor;
    private string _error = "";
    private string _received = "";
    private Raster? _receivedRaster;
    private string _draft = "CQ CQ DE N0CALL K";
    private Raster? _source;
    private string _sourceName = "Test card";
    private bool _listening;
    private bool _txing;
    private bool _txPending;
    private string _txStatus = "";
    private CancellationTokenSource? _txCts;
    private readonly SemaphoreSlim _txGate = new(1, 1);
    private readonly object _saveGate = new();
    private Task? _shutdownTask;
    private bool _shuttingDown;
    private bool _pttTesting;
    private CancellationTokenSource? _pttTestCts;
    private bool _rigConnected;
    private bool _rigBusy;
    private string _rigMessage = "";
    private float _level;
    private float _outLevel;
    private int _snr;
    private string _utc = "";
    private string _dxStatus = "Not connected";
    private bool _dxConnected;
    private bool _dxBusy;
    private int _decodeRevision;
    private int _captureGaps;
    private bool _captureStale;
    private string _saveStatus = "";
    private const int MaxDecodeRows = 100;

    public WorkbenchViewModel(PersistedState state, AudioEngine? audio = null)
    {
        State = state;
        Audio = audio ?? new AudioEngine();
        Cat = new CatLink();
        Qsos = new ObservableCollection<Qso>(state.Qsos);
        Bookmarks = new ObservableCollection<Bookmark>(state.Bookmarks);
        Macros = new ObservableCollection<Macro>(state.Macros);
        Spots = new ObservableCollection<Spot>(state.Spots);
        Params = DefaultsFor(State.ModeId);
        Draft = string.IsNullOrWhiteSpace(state.LastDraft) ? _draft : state.LastDraft;
        Dx = new DxClusterClient();
        Dx.StatusChanged += status => Dispatcher.UIThread.Post(() =>
        {
            DxStatus = status;
            DxConnected = Dx.IsConnected;
        });
        Dx.SpotReceived += spot => Dispatcher.UIThread.Post(() => AddSpot(new Spot
        {
            Call = spot.Call,
            FreqHz = spot.FreqHz,
            ModeId = spot.ModeId,
            Band = spot.Band,
            Spotter = spot.Spotter,
            Comment = spot.Comment,
            At = spot.At,
        }));

        Audio.MonitorStopped += message => Dispatcher.UIThread.Post(() =>
        {
            Listening = false;
            if (!string.IsNullOrWhiteSpace(message)) Error = message;
        });

        _meters = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _meters.Tick += (_, _) => UpdateMeters();
        _meters.Start();

        _decode = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _decode.Tick += (_, _) => TryDecode();
        _decode.Start();

        _saveTimer = new System.Threading.Timer(_ => SaveNow(), null, Timeout.Infinite, Timeout.Infinite);
        UpdateUtc();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? Changed;
    public event Action<Page, string?>? NavigationRequested;

    public PersistedState State { get; }
    public AudioEngine Audio { get; }
    public CatLink Cat { get; }
    public DxClusterClient Dx { get; }
    public DxFeedSettings DxFeed => State.DxFeed;
    public string DxStatus { get => _dxStatus; set => Set(ref _dxStatus, value); }
    public bool DxConnected { get => _dxConnected; set => Set(ref _dxConnected, value); }
    public bool DxBusy { get => _dxBusy; set => Set(ref _dxBusy, value); }

    public ObservableCollection<Qso> Qsos { get; }
    public ObservableCollection<DecodeMessage> Decodes { get; } = [];
    public ObservableCollection<Bookmark> Bookmarks { get; }
    public ObservableCollection<Macro> Macros { get; }
    public ObservableCollection<Spot> Spots { get; }

    public Prefs Prefs => State.Prefs;
    public AudioSettings AudioSettings => State.Audio;
    public RigConfig Rig => State.Rig;

    public ModeInfo Mode => ModeCatalog.ById(State.ModeId);
    public IMode? Modem =>
        Mode.NativeId is { } id && ModeRegistry.TryGet(id, out var modem) ? modem : null;
    public bool HasModem => ModeCatalog.CanTransmit(Mode);
    public bool IsImage => Mode.Family == ModeFamily.Picture;
    public TransmitReadiness TxReadiness => TransmitSafety.Check(
        Prefs.Callsign, HasModem, IsImage || !string.IsNullOrWhiteSpace(Draft),
        Rig.Ptt, Rig.Cat, RigConnected);
    public bool CanTransmit => !RigBusy && !PttTesting && TxReadiness.Ready;
    public string TxBlockReason => PttTesting
        ? "Finish the PTT test before transmitting."
        : RigBusy ? "Wait for the current rig operation to finish before transmitting."
        : TxReadiness.Reason;
    public Dictionary<string, double> Params { get; private set; }

    public Page Page
    {
        get => _page;
        private set => Set(ref _page, value);
    }

    public string? PendingAnchor => _pendingAnchor;

    public string Band
    {
        get => State.Band;
        set
        {
            if (State.Band == value) return;
            State.Band = value;
            State.DialHz = BandPlan.CallingFrequency(State.ModeId, value);
            ClearRx();
            Touch();
        }
    }

    public long DialHz
    {
        get => State.DialHz;
        set
        {
            var clamped = Math.Max(100_000, Math.Round((double)value));
            if (State.DialHz == (long)clamped) return;
            State.DialHz = (long)clamped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayHz));
            QueueSave();
            Changed?.Invoke();
        }
    }

    public double DisplayHz => Frequency.DisplayHz(DialHz, Mode.OffsetHz, State.VfoMode);
    public double CenterHz => DialHz + Mode.OffsetHz;

    public VfoMode VfoMode
    {
        get => State.VfoMode;
        set
        {
            if (State.VfoMode == value) return;
            State.VfoMode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayHz));
            QueueSave();
            Changed?.Invoke();
        }
    }

    public string Error
    {
        get => _error;
        set
        {
            if (Set(ref _error, value ?? "")) OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(Error);
    public string Received { get => _received; set => Set(ref _received, value); }
    public int DecodeRevision => _decodeRevision;
    public Raster? ReceivedRaster { get => _receivedRaster; set => Set(ref _receivedRaster, value); }
    public string Draft
    {
        get => _draft;
        set
        {
            if (Set(ref _draft, value)) NotifyTxReadiness();
        }
    }
    public Raster? Source { get => _source; set => Set(ref _source, value); }
    public string SourceName { get => _sourceName; set => Set(ref _sourceName, value); }
    public bool Listening { get => _listening; set => Set(ref _listening, value); }
    public bool Txing
    {
        get => _txing;
        set
        {
            if (Set(ref _txing, value))
            {
                OnPropertyChanged(nameof(TxBusy));
                OnPropertyChanged(nameof(PttActive));
            }
        }
    }
    public bool TxPending
    {
        get => _txPending;
        set
        {
            if (Set(ref _txPending, value)) OnPropertyChanged(nameof(TxBusy));
        }
    }
    public bool TxBusy => Txing || TxPending || _txCts is not null;
    public string TxStatus { get => _txStatus; set => Set(ref _txStatus, value); }
    public bool PttTesting
    {
        get => _pttTesting;
        set
        {
            if (Set(ref _pttTesting, value))
            {
                NotifyTxReadiness();
                OnPropertyChanged(nameof(PttActive));
            }
        }
    }
    public bool PttActive => Txing || PttTesting;
    public bool RigConnected
    {
        get => _rigConnected;
        set
        {
            if (Set(ref _rigConnected, value)) NotifyTxReadiness();
        }
    }
    public bool RigBusy
    {
        get => _rigBusy;
        set
        {
            if (Set(ref _rigBusy, value)) NotifyTxReadiness();
        }
    }
    public string RigMessage { get => _rigMessage; set => Set(ref _rigMessage, value); }
    public float Level { get => _level; set => Set(ref _level, value); }
    public float OutLevel { get => _outLevel; set => Set(ref _outLevel, value); }
    public int Snr { get => _snr; set => Set(ref _snr, value); }
    public string Utc { get => _utc; set => Set(ref _utc, value); }
    public int HardwareRate => Audio.HardwareRate;
    public string AudioMode => Audio.OutputMode;
    public int CaptureGaps => Audio.CaptureSnapshot.Gaps;
    public string AudioHealth => !Listening
        ? "capture closed"
        : _captureStale ? "capture stale"
        : CaptureGaps == 0 ? "capture clean" : $"{CaptureGaps} capture gap(s)";
    public string SaveStatus => _saveStatus;
    public string StorageNote => StateStore.LastLoadNote ?? "";

    public Func<string, Task<bool>>? ConfirmTransmit { get; set; }

    public void Go(Page page, string? anchor = null)
    {
        Page = page;
        _pendingAnchor = anchor;
        NavigationRequested?.Invoke(page, anchor);
    }

    public void SetMode(string id, bool resetDial = true)
    {
        var info = ModeCatalog.ById(id);
        if (State.ModeId == info.Id)
        {
            OnPropertyChanged(nameof(Mode));
            return;
        }
        State.ModeId = info.Id;
        Params = DefaultsFor(info.Id);
        if (resetDial) State.DialHz = BandPlan.CallingFrequency(info.Id, State.Band);
        ClearRx();
        _lastDecode = DateTime.MinValue;
        OnPropertyChanged(nameof(Mode));
        OnPropertyChanged(nameof(Modem));
        OnPropertyChanged(nameof(HasModem));
        OnPropertyChanged(nameof(IsImage));
        OnPropertyChanged(nameof(DialHz));
        OnPropertyChanged(nameof(DisplayHz));
        OnPropertyChanged(nameof(CenterHz));
        NotifyTxReadiness();
        QueueSave();
        Changed?.Invoke();
    }

    private static Dictionary<string, double> DefaultsFor(string modeId)
    {
        var info = ModeCatalog.ById(modeId);
        return info.NativeId is { } native && ModeRegistry.TryGet(native, out var modem)
            ? ModeParamValues.Defaults(modem)
            : new Dictionary<string, double>(StringComparer.Ordinal);
    }

    public void SetParam(string key, double value)
    {
        Params[key] = value;
        _lastDecode = DateTime.MinValue;
        OnPropertyChanged(nameof(Params));
        Changed?.Invoke();
    }

    public void SetBand(string id) => Band = id;
    public void SetVfoMode(VfoMode mode) => VfoMode = mode;
    public void SetDialHz(double hz) => DialHz = (long)Math.Round(hz);
    public void ClearRx()
    {
        Received = "";
        ReceivedRaster = null;
        Decodes.Clear();
        BumpDecodes();
    }

    public bool CanReply(DecodeMessage message)
        => !string.IsNullOrWhiteSpace(Prefs.Callsign) &&
           Ft8Message.ReplyTo(message, Prefs.Callsign, Prefs.Grid) is not null;

    public bool CanLog(DecodeMessage message)
        => message.HasCall && !message.IsCq &&
           !string.IsNullOrWhiteSpace(Prefs.Callsign) &&
           (message.ToCall is null ||
            string.Equals(message.ToCall, Prefs.Callsign, StringComparison.OrdinalIgnoreCase)) &&
           !string.Equals(message.FromCall, Prefs.Callsign, StringComparison.OrdinalIgnoreCase);

    public void ReplyToDecode(DecodeMessage message)
    {
        if (string.IsNullOrWhiteSpace(Prefs.Callsign))
        {
            Error = "Set your callsign in Setup before replying to a decode.";
            return;
        }
        var reply = Ft8Message.ReplyTo(message, Prefs.Callsign, Prefs.Grid);
        if (reply is null)
        {
            Error = "This decode has no reply target in the current QSO exchange.";
            return;
        }
        Draft = reply.Text;
        Error = "";
        OnPropertyChanged(nameof(Draft));
    }

    public void LogDecode(DecodeMessage message)
    {
        if (!CanLog(message)) return;
        var call = message.FromCall!.ToUpperInvariant();
        var duplicate = Qsos.Any(q =>
            string.Equals(q.Call, call, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(q.ModeId, Mode.Id, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(q.Band, Band, StringComparison.OrdinalIgnoreCase) &&
            Math.Abs((DateTimeOffset.UtcNow - q.Date).TotalHours) < 12);
        if (duplicate)
        {
            Error = $"{call} is already logged on {Band} {Mode.Name} within the last 12 hours.";
            return;
        }
        AddQso(new Qso
        {
            Call = message.FromCall!.ToUpperInvariant(),
            ModeId = Mode.Id,
            Band = Band,
            FreqHz = DialHz,
            Date = message.At == default ? DateTimeOffset.UtcNow : message.At,
            RstRcvd = message.Report ?? "",
            Notes = message.Text,
        });
        Go(Page.Log);
    }

    private void AddDecodes(string text)
    {
        var now = DateTimeOffset.UtcNow;
        var rows = Ft8Message.Parse(text, Prefs.Callsign, now);
        if (rows.Count == 0) return;
        foreach (var row in rows.Reverse())
        {
            // Slow modems return the same copy on every decode tick.
            var latest = Decodes.FirstOrDefault();
            if (row.FromCall is null && latest is not null && latest.Text == row.Text &&
                (now - latest.At).TotalSeconds < 4)
                continue;
            Decodes.Insert(0, row);
        }
        while (Decodes.Count > MaxDecodeRows) Decodes.RemoveAt(Decodes.Count - 1);
        BumpDecodes();
    }

    private void BumpDecodes()
    {
        _decodeRevision++;
        OnPropertyChanged(nameof(DecodeRevision));
        OnPropertyChanged(nameof(Decodes));
    }

    public string OffsetLabel => Frequency.OffsetLabel(Mode.OffsetHz);
    public string ModeFacts => $"{Mode.Bandwidth} Hz · {(Mode.Baud > 0 ? $"{Mode.Baud} Bd" : "frame")}";

    public void AddBookmark(string label)
    {
        var fallback = $"{Mode.Name} {Frequency.FormatHz(DisplayHz)}";
        Bookmarks.Insert(0, new Bookmark
        {
            Id = MacroText.Uid("bm"),
            Label = string.IsNullOrWhiteSpace(label) ? fallback : label.Trim(),
            ModeId = State.ModeId,
            Band = State.Band,
            DialHz = DialHz,
            Vfo = State.VfoMode,
            CreatedAt = DateTimeOffset.UtcNow,
        });
        while (Bookmarks.Count > 60) Bookmarks.RemoveAt(Bookmarks.Count - 1);
        Touch();
    }

    public void RemoveBookmark(string id)
    {
        var item = Bookmarks.FirstOrDefault(b => b.Id == id);
        if (item is not null) Bookmarks.Remove(item);
        Touch();
    }

    public void RestoreBookmark(Bookmark bookmark)
    {
        State.ModeId = ModeCatalog.ById(bookmark.ModeId).Id;
        Params = DefaultsFor(State.ModeId);
        State.Band = bookmark.Band;
        State.DialHz = bookmark.DialHz;
        State.VfoMode = bookmark.Vfo;
        ClearRx();
        OnPropertyChanged(nameof(Mode));
        OnPropertyChanged(nameof(Modem));
        OnPropertyChanged(nameof(HasModem));
        OnPropertyChanged(nameof(IsImage));
        OnPropertyChanged(nameof(DialHz));
        OnPropertyChanged(nameof(DisplayHz));
        OnPropertyChanged(nameof(CenterHz));
        NotifyTxReadiness();
        Go(Page.Operate);
        Touch();
    }

    public void AddQso(Qso qso)
    {
        if (string.IsNullOrWhiteSpace(qso.Id)) qso.Id = MacroText.Uid("qso");
        Qsos.Insert(0, qso);
        Touch();
    }

    public void RemoveQso(string id)
    {
        var item = Qsos.FirstOrDefault(q => q.Id == id);
        if (item is not null) Qsos.Remove(item);
        Touch();
    }

    public void ImportQsos(IEnumerable<Qso> rows)
    {
        foreach (var row in rows.Reverse()) Qsos.Insert(0, row);
        Touch();
    }

    public void AddSpot(Spot spot)
    {
        if (string.IsNullOrWhiteSpace(spot.Id)) spot.Id = MacroText.Uid("spot");
        Spots.Insert(0, spot);
        while (Spots.Count > 100) Spots.RemoveAt(Spots.Count - 1);
        Touch();
    }

    public void UpdatePrefs(Action<Prefs> change)
    {
        change(Prefs);
        OnPropertyChanged(nameof(Prefs));
        NotifyTxReadiness();
        Touch();
    }

    public void UpdateAudio(Action<AudioSettings> change)
    {
        change(AudioSettings);
        OnPropertyChanged(nameof(AudioSettings));
        Touch();
    }

    public void UpdateDxFeed(Action<DxFeedSettings> change)
    {
        change(DxFeed);
        OnPropertyChanged(nameof(DxFeed));
        Touch();
    }

    public async Task ConnectDxAsync()
    {
        DxBusy = true;
        try
        {
            await Dx.ConnectAsync(DxFeed);
        }
        catch (Exception ex)
        {
            DxStatus = "Cluster: " + ex.Message;
        }
        finally
        {
            DxBusy = false;
        }
    }

    public async Task DisconnectDxAsync()
    {
        DxBusy = true;
        try
        {
            await Dx.DisconnectAsync();
        }
        finally
        {
            DxBusy = false;
        }
    }

    public void UpdateRig(Action<RigConfig> change)
    {
        change(Rig);
        OnPropertyChanged(nameof(Rig));
        NotifyTxReadiness();
        Touch();
    }

    public void ResetData(string what)
    {
        switch (what)
        {
            case "log":
                Qsos.Clear();
                break;
            case "bookmarks":
                Bookmarks.Clear();
                break;
            case "macros":
                Macros.Clear();
                foreach (var macro in PersistedState.DefaultMacros()) Macros.Add(macro);
                break;
        }
        Touch();
    }

    public async Task ToggleListenAsync()
    {
        if (Listening)
        {
            Audio.StopMonitor();
            Listening = false;
            return;
        }
        try
        {
            Audio.SetInputLevel(AudioSettings.InputLevel);
            Audio.StartMonitor(AudioSettings);
            Listening = true;
            Error = "";
            _lastDecode = DateTime.MinValue;
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            Listening = false;
        }
        await Task.CompletedTask;
    }

    private async void TryDecode()
    {
        if (!Listening || _decoding || Modem is null) return;
        var modem = Modem;
        var cadence = Math.Max(250, modem.CadenceMs);
        if ((DateTime.UtcNow - _lastDecode).TotalMilliseconds < cadence) return;
        _lastDecode = DateTime.UtcNow;
        _decoding = true;
        var window = Math.Max(1, modem.WindowSeconds);
        var snapshot = new Dictionary<string, double>(Params, StringComparer.Ordinal);
        try
        {
            var audio = Audio.Recent(window);
            var result = await Task.Run(() => modem.Decode(audio, snapshot));
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (result.Raster is not null) ReceivedRaster = result.Raster;
                if (string.IsNullOrEmpty(result.Text)) return;
                var text = result.Text;
                AddDecodes(text);
                if (Received.Length == 0 || text.StartsWith(Received, StringComparison.Ordinal))
                    Received = text;
                else if (Received.Length <= text.Length)
                    Received = text;
            });
        }
        catch
        {
            // A bad block must never stop the decode loop.
        }
        finally
        {
            _decoding = false;
        }
    }

    public async Task TransmitAsync(string? text = null)
    {
        var modem = Modem;
        if (modem is null)
        {
            Error = $"{Mode.Name} has no modem in this build, so nothing can be sent.";
            return;
        }
        var payload = (text ?? Draft).Trim();
        if (payload.Length == 0)
        {
            Error = "There is nothing to transmit.";
            return;
        }
        if (!EnsureTransmitReady(true)) return;
        float[] samples;
        try
        {
            samples = modem.Encode(payload, Params);
        }
        catch (Exception ex)
        {
            Error = "The encoder failed: " + ex.Message;
            return;
        }

        await PlaySamplesAsync(samples, $"{Mode.Name} on {Frequency.FormatHz(DialHz)} MHz",
            modem.SlotSeconds);
    }

    public Task TransmitPictureAsync(Raster? picture = null)
    {
        if (Modem is null || !IsImage)
        {
            Error = $"{Mode.Name} cannot send pictures in this build.";
            return Task.CompletedTask;
        }
        if (!EnsureTransmitReady(true)) return Task.CompletedTask;
        var image = picture ?? Source ?? TestCard();
        float[]? samples;
        try
        {
            samples = Modem.EncodeImage(image, Params);
        }
        catch (Exception ex)
        {
            Error = "The picture encoder failed: " + ex.Message;
            return Task.CompletedTask;
        }
        if (samples is null || samples.Length == 0)
        {
            Error = "That picture could not be encoded.";
            return Task.CompletedTask;
        }
        return PlaySamplesAsync(samples, $"{Mode.Name} picture on {Frequency.FormatHz(DialHz)} MHz");
    }

    private async Task PlaySamplesAsync(float[] samples, string description, double? slotSeconds = null)
    {
        if (PttTesting)
        {
            Error = "Finish the PTT test before transmitting.";
            return;
        }
        if (_shuttingDown)
        {
            Error = "The workbench is shutting down; transmission was cancelled.";
            return;
        }
        if (!EnsureTransmitReady(true)) return;
        if (ConfirmTransmit is not null && Prefs.ConfirmTransmit &&
            !await ConfirmTransmit($"Transmit {description}?"))
            return;
        if (PttTesting)
        {
            Error = "Finish the PTT test before transmitting.";
            return;
        }
        if (_shuttingDown)
        {
            Error = "The workbench is shutting down; transmission was cancelled.";
            return;
        }
        if (!EnsureTransmitReady(true)) return;

        var cts = new CancellationTokenSource();
        Interlocked.Exchange(ref _txCts, cts)?.Cancel();
        OnPropertyChanged(nameof(TxBusy));
        await _txGate.WaitAsync();
        try
        {
            Error = "";
            var maxDuration = TimeSpan.FromSeconds(
                Math.Clamp(samples.Length / (double)AudioEngine.ModemRate + 2, 3, 600));
            var result = await new TransmitCoordinator().RunAsync(
                samples,
                slotSeconds,
                new EngineTransmitAudio(Audio, AudioSettings),
                new CatTransmitPtt(Cat, Rig.ToSettings(), message => RigMessage = message),
                SystemTransmitClock.Instance,
                maxDuration,
                cts.Token,
                phase: phase =>
                {
                    if (ReferenceEquals(_txCts, cts)) ApplyTxPhase(phase, slotSeconds);
                },
                pttLead: TimeSpan.FromMilliseconds(Rig.PttLeadMs));

            if (!Cat.IsConnected) RigConnected = false;
            if (result.Outcome == TransmitOutcome.PttReleaseFailed)
            {
                // This can arrive after a newer transmission has replaced the
                // current token; never hide a PTT that may still be asserted.
                Error = result.Message ?? "PTT release failed.";
                RigMessage = Error;
            }
            if (!ReferenceEquals(_txCts, cts)) return;
            switch (result.Outcome)
            {
                case TransmitOutcome.PttFailed:
                case TransmitOutcome.AudioFailed:
                case TransmitOutcome.TimedOut:
                    Error = result.Message ?? "Transmission was aborted.";
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            // Stop or shutdown cancelled this transmission; there is no PTT to release here.
        }
        catch (Exception ex)
        {
            if (ReferenceEquals(_txCts, cts)) Error = "The transmitter failed: " + ex.Message;
        }
        finally
        {
            if (ReferenceEquals(_txCts, cts))
            {
                _txCts = null;
                TxPending = false;
                Txing = false;
                TxStatus = "";
                OnPropertyChanged(nameof(TxBusy));
            }
            cts.Dispose();
            _txGate.Release();
        }
    }

    private bool EnsureTransmitReady(bool payloadPresent)
    {
        if (RigBusy)
        {
            Error = "Wait for the current rig operation to finish before transmitting.";
            return false;
        }
        var check = TransmitSafety.Check(Prefs.Callsign, HasModem, payloadPresent,
            Rig.Ptt, Rig.Cat, RigConnected);
        if (check.Ready) return true;
        Error = check.Reason;
        return false;
    }

    private void ApplyTxPhase(TransmitPhase phase, double? slotSeconds)
    {
        switch (phase)
        {
            case TransmitPhase.Preparing:
                TxPending = true;
                TxStatus = $"{Mode.Name}: preparing audio";
                break;
            case TransmitPhase.Waiting:
                TxPending = true;
                TxStatus = $"{Mode.Name}: waiting for the next {slotSeconds:0.#} s UTC slot";
                break;
            case TransmitPhase.Keyed:
                TxPending = false;
                Txing = true;
                TxStatus = $"{Mode.Name}: PTT on";
                break;
            case TransmitPhase.Transmitting:
                Txing = true;
                TxStatus = $"{Mode.Name}: transmitting";
                break;
        }
    }

    private sealed class EngineTransmitAudio : ITransmitAudio
    {
        private readonly AudioEngine _audio;
        private readonly AudioSettings _settings;

        public EngineTransmitAudio(AudioEngine audio, AudioSettings settings)
        {
            _audio = audio;
            _settings = settings;
        }

        public Task<ITransmitPlayback> PrepareAsync(float[] samples, CancellationToken cancellationToken)
            => _audio.PrepareAsync(samples, _settings, cancellationToken);
    }

    private sealed class CatTransmitPtt : ITransmitPtt
    {
        private readonly CatLink _cat;
        private readonly RigSettings _settings;
        private readonly Action<string> _report;

        public CatTransmitPtt(CatLink cat, RigSettings settings, Action<string> report)
        {
            _cat = cat;
            _settings = settings;
            _report = report;
        }

        public async Task<bool> SetAsync(bool transmit, CancellationToken cancellationToken)
        {
            try
            {
                await _cat.SetPttAsync(transmit, _settings, cancellationToken);
                return true;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _report("PTT: " + ex.Message);
                return false;
            }
        }
    }

    public void StopTransmit()
    {
        _txCts?.Cancel();
        try { _pttTestCts?.Cancel(); }
        catch (ObjectDisposedException) { /* The test finished as the stop arrived. */ }
        Audio.StopPlayback();
        TxPending = false;
        Txing = false;
        TxStatus = "";
        OnPropertyChanged(nameof(PttActive));
        // The coordinator owns PTT release in its finally block; a second
        // fire-and-forget release here could race shutdown's final unkey.
    }

    public async Task ConnectRigAsync()
    {
        if (TxBusy || PttTesting || RigBusy)
        {
            RigMessage = TxBusy || PttTesting
                ? "Stop transmitting before changing the rig link."
                : "Wait for the current rig operation to finish.";
            return;
        }
        RigBusy = true;
        RigMessage = "";
        try
        {
            await Cat.ConnectAsync(Rig.ToSettings());
            RigConnected = Cat.IsConnected;
            RigMessage = Cat.LastMessage;
        }
        catch (Exception ex)
        {
            RigConnected = false;
            RigMessage = ex.Message;
        }
        finally
        {
            RigBusy = false;
        }
    }

    public async Task DisconnectRigAsync()
    {
        if (TxBusy || PttTesting || RigBusy)
        {
            RigMessage = TxBusy || PttTesting
                ? "Stop transmitting before changing the rig link."
                : "Wait for the current rig operation to finish.";
            return;
        }
        RigBusy = true;
        try
        {
            await Cat.DisconnectAsync();
            RigConnected = false;
            RigMessage = Cat.LastMessage;
        }
        finally
        {
            RigBusy = false;
        }
    }

    public async Task SendFrequencyToRigAsync()
    {
        if (!RigConnected)
        {
            RigMessage = "Connect the rig link first.";
            return;
        }
        if (TxBusy || PttTesting || RigBusy)
        {
            RigMessage = TxBusy || PttTesting
                ? "Stop transmitting before changing the rig frequency."
                : "Wait for the current rig operation to finish.";
            return;
        }
        RigBusy = true;
        try
        {
            await Cat.SetFrequencyAsync(DialHz);
            RigMessage = $"Sent {Frequency.FormatHz(DialHz)} to the rig.";
        }
        catch (Exception ex)
        {
            RigConnected = Cat.IsConnected;
            RigMessage = ex.Message;
        }
        finally
        {
            RigBusy = false;
        }
    }

    public async Task ReadFrequencyFromRigAsync()
    {
        if (!RigConnected)
        {
            RigMessage = "Connect the rig link first.";
            return;
        }
        if (TxBusy || PttTesting || RigBusy)
        {
            RigMessage = TxBusy || PttTesting
                ? "Stop transmitting before reading the rig frequency."
                : "Wait for the current rig operation to finish.";
            return;
        }
        RigBusy = true;
        try
        {
            var hz = await Cat.ReadFrequencyAsync();
            if (hz is null)
            {
                if (!Cat.IsConnected)
                {
                    RigConnected = false;
                    RigMessage = string.IsNullOrWhiteSpace(Cat.LastMessage)
                        ? "The CAT link closed during frequency readback."
                        : Cat.LastMessage;
                }
                else
                {
                    RigMessage = "The rig did not return a frequency. Simulated and some CAT links do not support readback.";
                }
                return;
            }
            DialHz = hz.Value;
            RigMessage = $"Rig is on {Frequency.FormatHz(hz.Value)}.";
        }
        catch (Exception ex)
        {
            RigConnected = Cat.IsConnected;
            RigMessage = ex.Message;
        }
        finally
        {
            RigBusy = false;
        }
    }

    public async Task TestPttAsync()
    {
        if (!RigConnected)
        {
            RigMessage = "Connect the rig link first.";
            return;
        }
        if (RigBusy)
        {
            RigMessage = "Wait for the current rig operation to finish.";
            return;
        }
        if (TxBusy || _txCts is not null)
        {
            RigMessage = "Stop transmitting before testing PTT.";
            return;
        }
        if (_shuttingDown)
        {
            RigMessage = "The workbench is shutting down.";
            return;
        }

        // A PTT test also owns the transmitter, so shutdown must wait for its
        // release just as it waits for a normal transmission.
        var testCts = new CancellationTokenSource();
        try { _pttTestCts?.Cancel(); }
        catch (ObjectDisposedException) { /* Previous test already finished. */ }
        _pttTestCts = testCts;
        await _txGate.WaitAsync();
        try
        {
            if (_shuttingDown || TxBusy || _txCts is not null)
            {
                RigMessage = "Stop transmitting before testing PTT.";
                return;
            }
            PttTesting = true;
            var keyed = false;
            var keyAttempted = false;
            try
            {
                keyAttempted = true;
                await Cat.SetPttAsync(true, Rig.ToSettings());
                keyed = true;
                await Task.Delay(2000, testCts.Token);
                await Cat.SetPttAsync(false, Rig.ToSettings());
                keyed = false;
            }
            catch (OperationCanceledException)
            {
                RigMessage = "PTT test stopped.";
            }
            catch (Exception ex)
            {
                RigConnected = Cat.IsConnected;
                RigMessage = "PTT failed: " + ex.Message;
            }
            finally
            {
                if (keyed || keyAttempted)
                {
                    try { await Cat.SetPttAsync(false, Rig.ToSettings()); }
                    catch (Exception release) { RigMessage = "PTT release failed: " + release.Message; }
                }
                PttTesting = false;
            }
        }
        finally
        {
            Interlocked.CompareExchange(ref _pttTestCts, null, testCts);
            testCts.Dispose();
            _txGate.Release();
        }
    }

    private void UpdateMeters()
    {
        if (Listening)
        {
            Level = Audio.Level;
            Snr = Audio.SnrDb();
            var capture = Audio.CaptureSnapshot;
            var stale = capture.LastBlockAt is { } last &&
                        DateTimeOffset.UtcNow - last > TimeSpan.FromSeconds(2);
            if (stale != _captureStale)
            {
                _captureStale = stale;
                OnPropertyChanged(nameof(AudioHealth));
            }
            if (capture.Gaps != _captureGaps)
            {
                _captureGaps = capture.Gaps;
                OnPropertyChanged(nameof(CaptureGaps));
                OnPropertyChanged(nameof(AudioHealth));
            }
        }
        else
        {
            Level = 0;
            Snr = 0;
        }
        OutLevel = Audio.OutputLevel;
        UpdateUtc();
        if (Txing && !Audio.IsPlaying)
        {
            Txing = false;
            OnPropertyChanged(nameof(PttActive));
        }
    }

    private void UpdateUtc() => Utc = DateTime.UtcNow.ToString("yyyy-MM-dd · HH:mm:ss") + "Z";

    public void MarkChanged() => Touch();

    private void Touch()
    {
        QueueSave();
        Changed?.Invoke();
    }

    private void QueueSave()
    {
        _dirty = true;
        _saveTimer.Change(500, Timeout.Infinite);
    }

    public void SaveNow()
    {
        lock (_saveGate)
        {
            if (!_dirty) return;
            _dirty = false;
            try
            {
                State.Qsos = Qsos.ToList();
                State.Bookmarks = Bookmarks.ToList();
                State.Macros = Macros.ToList();
                State.Spots = Spots.ToList();
                State.LastDraft = Draft;
                StateStore.Save(State);
                if (_saveStatus.Length > 0)
                {
                    _saveStatus = "";
                    OnPropertyChanged(nameof(SaveStatus));
                }
            }
            catch (Exception ex)
            {
                // Keep the dirty flag so the next debounce retries after a transient
                // file lock instead of silently losing the latest session changes.
                _dirty = true;
                _saveStatus = "State save failed: " + ex.Message;
                OnPropertyChanged(nameof(SaveStatus));
                // Retry the debounce instead of waiting for the next unrelated edit.
                try { _saveTimer.Change(2000, Timeout.Infinite); }
                catch (ObjectDisposedException) { /* The window is closing. */ }
            }
        }
    }

    /// <summary>
    /// Stop accepting transmissions, cancel the active one, and wait for it to
    /// release PTT and dispose its prepared audio before touching the links.
    /// </summary>
    public Task ShutdownAsync() => _shutdownTask ??= ShutdownCoreAsync();

    private async Task ShutdownCoreAsync()
    {
        _shuttingDown = true;
        SaveNow();
        _meters.Stop();
        _decode.Stop();
        _txCts?.Cancel();
        try { _pttTestCts?.Cancel(); }
        catch (ObjectDisposedException) { /* The test finished as shutdown started. */ }

        try
        {
            await _txGate.WaitAsync();
            _txGate.Release();
        }
        catch (Exception ex)
        {
            Error = "Shutdown: could not wait for the transmitter: " + ex.Message;
        }

        // A normal coordinator release or a PTT-test release should have
        // happened already. Retry once here so a failed release is not hidden
        // by disconnect and disposal.
        if (Cat.IsConnected)
        {
            try
            {
                await Cat.SetPttAsync(false, Rig.ToSettings());
            }
            catch (Exception ex)
            {
                Error = "Shutdown PTT release failed: " + ex.Message;
                RigMessage = Error;
            }
        }

        try { Audio.StopMonitor(); }
        catch (Exception ex) { Error = "Shutdown audio stop failed: " + ex.Message; }

        try { Audio.StopPlayback(); }
        catch (Exception ex) { Error = "Shutdown audio stop failed: " + ex.Message; }

        try
        {
            await Cat.DisconnectAsync();
        }
        catch (Exception ex)
        {
            Error = "Shutdown CAT disconnect failed: " + ex.Message;
            RigMessage = Error;
        }

        RigConnected = false;
    }

    public void Dispose()
    {
        Audio.Dispose();
        Cat.Dispose();
        Dx.Dispose();
        _saveTimer.Dispose();
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void NotifyTxReadiness()
    {
        OnPropertyChanged(nameof(TxReadiness));
        OnPropertyChanged(nameof(CanTransmit));
        OnPropertyChanged(nameof(TxBlockReason));
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    public static Raster TestCard()
    {
        const int w = 320;
        const int h = 240;
        var data = new byte[w * h * 3];
        int[][] bars =
        [
            [235, 235, 235], [235, 225, 40], [40, 225, 225], [40, 210, 60],
            [220, 50, 220], [220, 50, 50], [50, 60, 220], [15, 15, 15],
        ];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var at = (y * w + x) * 3;
                if (y < 140)
                {
                    var bar = bars[Math.Min(7, (int)(x / (double)w * 8))];
                    data[at] = (byte)bar[0];
                    data[at + 1] = (byte)bar[1];
                    data[at + 2] = (byte)bar[2];
                }
                else
                {
                    var ramp = (byte)Math.Round(x / (double)(w - 1) * 255);
                    var value = y > 200 ? ramp : (byte)(255 - ramp);
                    data[at] = value;
                    data[at + 1] = value;
                    data[at + 2] = value;
                }
                var cross = Math.Abs(y - 172) < 3 || Math.Abs(x - w / 2) < 3;
                if (cross && y is >= 140 and <= 200)
                {
                    data[at] = 255;
                    data[at + 1] = 145;
                    data[at + 2] = 55;
                }
            }
        }
        return new Raster(w, h, data, 3);
    }
}
