using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Baudwork.Core.Modes;
using Baudwork.App.Services;

namespace Baudwork.App.Views;

public sealed class OperatePage : PageBase
{
    private string _builtMode = "";
    private Button _listen = null!;
    private Button _transmit = null!;
    private TextBlock _title = null!;
    private TextBlock _subtitle = null!;
    private TextBlock _txStatus = null!;
    private StackPanel _rxList = null!;
    private ScrollViewer _rxScroll = null!;
    private TextBlock _empty = null!;
    private int _decodeRevision = -1;
    private RasterImage _rxImage = null!;
    private TextBox _draft = null!;
    private Button _send = null!;
    private Button _sendFrame = null!;
    private RasterImage _sourcePreview = null!;
    private TextBlock _sourceName = null!;
    private WaterfallControl? _waterfall;
    private Button _pause = null!;
    private ComboBox _timeSpan = null!;
    private bool _builtWaterfall;

    public OperatePage(WorkbenchViewModel vm) : base(vm) => Rebuild();

    protected override void Build()
    {
        _builtMode = Vm.Mode.Id;
        PageStack.Children.Add(BuildHeader());
        if (!Vm.HasModem) PageStack.Children.Add(BuildWarning());

        var main = new StackPanel { Spacing = 14 };
        main.Children.Add(BuildWaterfall());
        main.Children.Add(BuildReceived());
        main.Children.Add(BuildCompose());

        var side = new StackPanel { Spacing = 12 };
        var vfo = new VfoPanel(Vm);
        RegisterAnchor("bookmarks", vfo);
        side.Children.Add(vfo);
        side.Children.Add(new AudioPanel(Vm));

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,336") };
        grid.Children.Add(main);
        Grid.SetColumn(side, 1);
        side.Margin = new Thickness(14, 0, 0, 0);
        grid.Children.Add(side);
        PageStack.Children.Add(grid);
        Refresh();
    }

    private Control BuildHeader()
    {
        _title = Ui.T(Vm.Mode.Name, "h1");
        _subtitle = Ui.T("", "lede");
        _txStatus = Ui.T("", "hint");
        _txStatus.IsVisible = false;
        var left = Ui.V(2, Ui.T("OPERATE", "eyebrow"), _title, _subtitle, _txStatus);
        _listen = Ui.B(Vm.Listening ? "Listening" : "Listen", () => _ = Vm.ToggleListenAsync());
        _transmit = Ui.B("Transmit", () =>
        {
            if (Vm.TxBusy || Vm.PttTesting) Vm.StopTransmit();
            else _ = Vm.TransmitAsync();
        }, "tx");
        var actions = Ui.H(8, _listen, _transmit);
        actions.VerticalAlignment = VerticalAlignment.Bottom;
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(left);
        Grid.SetColumn(actions, 1);
        grid.Children.Add(actions);
        return grid;
    }

    private Control BuildWarning()
    {
        var note = !string.IsNullOrWhiteSpace(Vm.Mode.Note)
            ? Vm.Mode.Note
            : Vm.Mode.NativeId is not null
                ? "The native decoder could not be loaded. Check that ft8.dll is beside the application."
                : "Its waveform is catalogued with real timing and bandwidth, but transmit is disabled so nothing false goes on the air.";
        var content = Ui.V(3,
            Ui.T($"{Vm.Mode.Name} has no modem in this build.", "h2"),
            Ui.T(note, "hint"));
        content.Children.Add(Ui.B("Pick a working mode", () => Vm.Go(Page.Modes), "link"));
        var border = new Border
        {
            Classes = { "warn" },
            Child = content,
        };
        return border;
    }

    private Control BuildWaterfall()
    {
        _waterfall = null;
        _builtWaterfall = Vm.AudioSettings.Waterfall;
        var stack = new StackPanel();
        if (Vm.AudioSettings.Waterfall)
        {
            _waterfall = new WaterfallControl
            {
                Engine = Vm.Audio,
                Live = Vm.Listening,
                Tone = Vm.Params.GetValueOrDefault("tone", 1500),
                Bandwidth = Vm.Mode.Bandwidth,
                Span = 3000 / Math.Max(1, Vm.AudioSettings.WaterfallZoom),
                Height = 236,
            };
            if (Vm.Modem is not null && Vm.Params.ContainsKey("tone"))
                _waterfall.Tune = hz => Vm.SetParam("tone", Math.Clamp(hz, 300, 2800));
            stack.Children.Add(_waterfall);
        }
        else
        {
            stack.Children.Add(new Border
            {
                Height = 236,
                Background = Ui.Brush("#070A0E"),
                Child = new TextBlock
                {
                    Text = "Waterfall hidden — enable it in the audio panel.",
                    Foreground = Ui.MutedBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            });
        }

        stack.Children.Add(BuildWaterfallBar());
        stack.Children.Add(BuildControls());
        return Ui.Panel(stack);
    }

    private Control BuildWaterfallBar()
    {
        _pause = Ui.B("Pause", TogglePause, "link");
        _pause.IsEnabled = _waterfall is not null;

        var left = Ui.B("◀", () => _waterfall?.PanBy(-Math.Max(50, _waterfall.Span * 0.25)), "link");
        var centre = Ui.B("Centre", () => _waterfall?.Center(), "link");
        var right = Ui.B("▶", () => _waterfall?.PanBy(Math.Max(50, _waterfall.Span * 0.25)), "link");
        left.IsEnabled = centre.IsEnabled = right.IsEnabled = _waterfall is not null;

        var spans = new[] { 5.0, 10, 15, 30, 60, 120 };
        var selected = Array.FindIndex(spans, value => Math.Abs(value - Vm.AudioSettings.WaterfallSeconds) < 0.01);
        _timeSpan = Ui.Select(spans.Select(value => $"{value:0} s").ToList(), Math.Max(0, selected), index =>
        {
            var seconds = spans[Math.Clamp(index, 0, spans.Length - 1)];
            Vm.UpdateAudio(a => a.WaterfallSeconds = seconds);
            if (_waterfall is not null) _waterfall.TimeSpanSeconds = seconds;
        });
        _timeSpan.Width = 86;
        _timeSpan.IsEnabled = _waterfall is not null;

        var bar = Ui.H(10,
            _pause,
            left,
            centre,
            right,
            Ui.T("history", "fieldLabel"),
            _timeSpan);
        bar.Margin = new Thickness(16, 8, 16, 2);
        return bar;
    }

    private void TogglePause()
    {
        if (_waterfall is null) return;
        _waterfall.Paused = !_waterfall.Paused;
        _pause.Content = _waterfall.Paused ? "Resume" : "Pause";
    }

    private Control BuildControls()
    {
        var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
        var modem = Vm.Modem;
        if (modem is not null)
        {
            foreach (var param in modem.Params)
            {
                if (param.Max > param.Min)
                {
                    var value = Vm.Params.GetValueOrDefault(param.Key, param.Def);
                    var valueLabel = Ui.Mono($"{Math.Round(value * 10) / 10} {param.Unit}", 10.5);
                    var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
                    head.Children.Add(Ui.T(param.Label.ToUpperInvariant(), "fieldLabel"));
                    Grid.SetColumn(valueLabel, 1);
                    head.Children.Add(valueLabel);
                    var slider = Ui.Slider(param.Min, param.Max, value, param.Step, v =>
                    {
                        Vm.SetParam(param.Key, v);
                        valueLabel.Text = $"{Math.Round(v * 10) / 10} {param.Unit}";
                    });
                    var control = Ui.V(4, head, slider);
                    control.Width = 218;
                    control.Margin = new Thickness(0, 0, 22, 0);
                    wrap.Children.Add(control);
                }
                else
                {
                    var fixedFact = Ui.T($"{param.Def:0.##} {param.Unit}", "hint");
                    fixedFact.Margin = new Thickness(0, 0, 12, 0);
                    wrap.Children.Add(fixedFact);
                }
            }
        }
        var bandwidthFact = Ui.T($"{Vm.Mode.Bandwidth} Hz wide", "hint");
        bandwidthFact.Margin = new Thickness(0, 0, 12, 0);
        wrap.Children.Add(bandwidthFact);
        wrap.Children.Add(Ui.T($"{Vm.Mode.OffsetHz} Hz offset", "hint"));
        var controls = Ui.V(10, wrap);
        controls.Margin = new Thickness(16, 12, 16, 14);
        return controls;
    }

    private Control BuildReceived()
    {
        _rxImage = new RasterImage { Height = 250, HorizontalAlignment = HorizontalAlignment.Left };
        _rxList = new StackPanel { Spacing = 2 };
        _rxScroll = new ScrollViewer
        {
            Content = _rxList,
            MaxHeight = 260,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };
        _empty = Ui.Empty("");
        var body = Ui.V(8, _rxImage, _rxScroll, _empty);
        body.Margin = new Thickness(16, 10, 16, 14);

        var copy = Ui.B("Copy", async () =>
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            var text = Vm.Decodes.Count == 0
                ? Vm.Received
                : string.Join(Environment.NewLine, Vm.Decodes.Select(message => message.Text));
            if (clipboard is not null) await clipboard.SetTextAsync(text);
        }, "link");
        var clear = Ui.B("Clear", Vm.ClearRx, "link");
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        head.Children.Add(Ui.T("RECEIVED", "sectionTitle"));
        var actions = Ui.H(12, copy, clear);
        Grid.SetColumn(actions, 1);
        head.Children.Add(actions);
        var header = new Border
        {
            BorderBrush = Ui.LineBrush,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(16, 10),
            Child = head,
        };
        return Ui.Panel(Ui.V(0, header, body));
    }

    private void FillDecodes()
    {
        _rxList.Children.Clear();
        foreach (var message in Vm.Decodes)
        {
            var meta = new List<string>();
            if (message.SnrDb is { } snr) meta.Add($"{snr:+0;-0;0} dB");
            if (message.FrequencyHz is { } frequency) meta.Add($"{frequency} Hz");
            if (message.TimeSeconds is { } time) meta.Add($"{time:0.0}s");
            meta.Add(message.At.ToUniversalTime().ToString("HH:mm:ss") + "Z");

            var text = Ui.Mono(message.Text, 12.5);
            text.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
            var left = Ui.V(2, Ui.T(string.Join(" · ", meta), "hint mono"), text);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            if (Vm.CanReply(message))
                actions.Children.Add(Ui.B("Reply", () => Vm.ReplyToDecode(message), "link"));
            if (Vm.CanLog(message))
                actions.Children.Add(Ui.B("Log", () => Vm.LogDecode(message), "link"));

            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            row.Children.Add(left);
            Grid.SetColumn(actions, 1);
            actions.Margin = new Thickness(12, 0, 0, 0);
            row.Children.Add(actions);
            _rxList.Children.Add(new Border
            {
                BorderBrush = Ui.LineBrush,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 5),
                Child = row,
            });
        }
    }

    private Control BuildCompose()
    {
        if (Vm.IsImage)
        {
            _sourcePreview = new RasterImage { Width = 132, Height = 80, Raster = Vm.Source ?? TestCard() };
            _sourceName = Ui.T(Vm.SourceName, "hint");
            var meta = Ui.V(3, _sourceName, Ui.T($"{Vm.Mode.Name} · one frame per transmission", "hint"));
            var source = Ui.H(12, _sourcePreview, meta);
            source.VerticalAlignment = VerticalAlignment.Center;
            var choose = Ui.B("Choose image", async () => await ChooseImageAsync());
            _sendFrame = Ui.B("Send frame", () =>
            {
                if (Vm.TxBusy) Vm.StopTransmit();
                else _ = Vm.TransmitPictureAsync(Vm.Source ?? TestCard());
            }, "tx");
            var imageGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
            imageGrid.Children.Add(source);
            Grid.SetColumn(choose, 1);
            choose.Margin = new Thickness(8, 0);
            imageGrid.Children.Add(choose);
            Grid.SetColumn(_sendFrame, 2);
            imageGrid.Children.Add(_sendFrame);
            var padded = new Border { Padding = new Thickness(14), Child = imageGrid };
            return Ui.Panel(padded);
        }

        _draft = Ui.Input(Vm.Draft, Vm.HasModem ? "Type a message" : "This mode has no encoder in this build");
        _draft.TextChanged += (_, _) => Vm.Draft = _draft.Text ?? "";
        _draft.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) _ = Vm.TransmitAsync();
        };
        _send = Ui.B($"Send · {Vm.Mode.Name}", () =>
        {
            if (Vm.TxBusy) Vm.StopTransmit();
            else _ = Vm.TransmitAsync();
        }, "primary");
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(_draft);
        Grid.SetColumn(_send, 1);
        _send.Margin = new Thickness(8, 0, 0, 0);
        grid.Children.Add(_send);
        return Ui.Panel(new Border { Padding = new Thickness(12), Child = grid });
    }

    private async Task ChooseImageAsync()
    {
        var top = TopLevel.GetTopLevel(this);
        if (top is null) return;
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Choose a picture for SSTV",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Images")
                {
                    Patterns = ["*.png", "*.jpg", "*.jpeg", "*.bmp", "*.webp", "*.gif"],
                },
            ],
        });
        if (files.Count == 0) return;
        var path = files[0].TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path)) return;
        var raster = ImageLoader.Load(path);
        if (raster is null)
        {
            Vm.Error = "That file could not be read as an image.";
            return;
        }
        Vm.Source = raster;
        Vm.SourceName = Path.GetFileName(path);
        Refresh();
    }

    private static Raster TestCard() => WorkbenchViewModel.TestCard();

    private void Refresh()
    {
        if (_listen is null) return;
        _title.Text = Vm.Mode.Name;
        _subtitle.Text = $"{Vm.Mode.Summary} · {Vm.Mode.Bandwidth} Hz" +
                         (Vm.HasModem ? " · modem ready" : " · catalogue entry");
        _listen.Content = Vm.Listening ? "Listening" : "Listen";
        Ui.SetClass(_listen, "on", Vm.Listening);
        var stopping = Vm.TxBusy || Vm.PttTesting;
        _transmit.Content = stopping ? "Stop" : "Transmit";
        _transmit.IsEnabled = stopping || Vm.CanTransmit;
        ToolTip.SetTip(_transmit, Vm.TxBlockReason);
        _txStatus.Text = !string.IsNullOrWhiteSpace(Vm.TxStatus) ? Vm.TxStatus : Vm.TxBlockReason;
        _txStatus.IsVisible = !string.IsNullOrWhiteSpace(_txStatus.Text);

        var hasImage = Vm.ReceivedRaster is not null;
        _rxImage.IsVisible = hasImage;
        _rxImage.Raster = Vm.ReceivedRaster;
        if (_decodeRevision != Vm.DecodeRevision)
        {
            _decodeRevision = Vm.DecodeRevision;
            FillDecodes();
        }
        _rxScroll.IsVisible = Vm.Decodes.Count > 0;
        _empty.IsVisible = !hasImage && Vm.Decodes.Count == 0;
        _empty.Text = !Vm.HasModem
            ? "No demodulator for this mode, so nothing will appear here."
            : !Vm.Listening
                ? "Press Listen to decode off the air, or Transmit to send."
                : Vm.IsImage
                    ? "Listening for a picture. Frames appear as they arrive."
                    : "Listening. Nothing readable on the dial yet.";

        if (_waterfall is not null)
        {
            _waterfall.Live = Vm.Listening;
            _waterfall.Tone = Vm.Params.GetValueOrDefault("tone", 1500);
            _waterfall.Bandwidth = Vm.Mode.Bandwidth;
            _waterfall.Span = 3000 / Math.Max(1, Vm.AudioSettings.WaterfallZoom);
            _waterfall.TimeSpanSeconds = Vm.AudioSettings.WaterfallSeconds;
            if (_pause is not null) _pause.Content = _waterfall.Paused ? "Resume" : "Pause";
        }
        if (_draft is not null && !_draft.IsFocused) _draft.Text = Vm.Draft;
        if (_send is not null)
        {
            _send.IsEnabled = !Vm.PttTesting && Vm.CanTransmit;
            _send.Content = Vm.TxBusy ? "Stop" : $"Send · {Vm.Mode.Name}";
            ToolTip.SetTip(_send, Vm.TxBlockReason);
        }
        if (_sourcePreview is not null)
        {
            _sourcePreview.Raster = Vm.Source ?? TestCard();
            _sourceName.Text = Vm.SourceName;
            _sendFrame.Content = Vm.TxBusy ? "Stop" : "Send frame";
            _sendFrame.IsEnabled = !Vm.PttTesting && Vm.CanTransmit;
            ToolTip.SetTip(_sendFrame, Vm.TxBlockReason);
        }
    }

    protected override void OnVmChanged()
    {
        if (Vm.Mode.Id != _builtMode || Vm.AudioSettings.Waterfall != _builtWaterfall)
        {
            Rebuild();
            return;
        }
        Refresh();
    }

    protected override void OnVmPropertyChanged(string? propertyName)
    {
        if (propertyName is nameof(WorkbenchViewModel.Mode))
        {
            if (Vm.Mode.Id != _builtMode) Rebuild();
            return;
        }
        if (propertyName is nameof(WorkbenchViewModel.Received) or nameof(WorkbenchViewModel.ReceivedRaster)
            or nameof(WorkbenchViewModel.DecodeRevision) or nameof(WorkbenchViewModel.Listening)
            or nameof(WorkbenchViewModel.Txing) or nameof(WorkbenchViewModel.TxPending)
            or nameof(WorkbenchViewModel.TxBusy)
            or nameof(WorkbenchViewModel.TxStatus) or nameof(WorkbenchViewModel.PttTesting)
            or nameof(WorkbenchViewModel.Draft) or nameof(WorkbenchViewModel.Source)
            or nameof(WorkbenchViewModel.SourceName) or nameof(WorkbenchViewModel.RigConnected)
            or nameof(WorkbenchViewModel.CanTransmit) or nameof(WorkbenchViewModel.TxBlockReason))
            Refresh();
    }
}
