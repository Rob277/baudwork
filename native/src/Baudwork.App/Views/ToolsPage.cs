using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Baudwork.Core.Modes;
using Baudwork.App.Services;

namespace Baudwork.App.Views;

public sealed class ToolsPage : PageBase
{
    private static readonly (string Id, string Label, string Hint)[] Sections =
    [
        ("macros", "Macros", "Canned exchanges with {CALL}, {MYCALL}, {GRID} and {RST}."),
        ("keyer", "Keyer", "Generate CW sidetone locally; key the rig by hand or through PTT."),
        ("cw-reader", "CW reader", "Decode the last few seconds of receiver audio."),
        ("signal", "Signal generator", "A clean tone for audio chain checks."),
        ("fft", "FFT analyser", "The same spectrum the waterfall uses."),
    ];

    private StackPanel _host = null!;
    private readonly List<(string Id, Button Button)> _tabs = [];
    private string _section = "macros";
    private FftControl? _fft;

    public ToolsPage(WorkbenchViewModel vm) : base(vm) => Rebuild();

    protected override void Build()
    {
        PageStack.Children.Add(Ui.V(3,
            Ui.T("TOOLS", "eyebrow"),
            Ui.T("Bench utilities.", "h1"),
            Ui.T("Macros, keying, a CW reader, a signal generator and a live FFT. Nothing here changes your log.", "lede")));

        var tabs = new WrapPanel { Orientation = Orientation.Horizontal };
        _tabs.Clear();
        foreach (var (id, label, _) in Sections)
        {
            var button = Ui.B(label, () => ShowSection(id), "chip");
            button.Margin = new Thickness(0, 0, 6, 6);
            _tabs.Add((id, button));
            tabs.Children.Add(button);
        }
        PageStack.Children.Add(tabs);
        _host = new StackPanel { Spacing = 14 };
        PageStack.Children.Add(_host);
        ShowSection(_section);
    }

    public void ShowSection(string? section)
    {
        var match = Sections.FirstOrDefault(s => string.Equals(s.Id, section, StringComparison.OrdinalIgnoreCase));
        _section = match.Id ?? "macros";
        foreach (var (id, button) in _tabs) Ui.SetClass(button, "on", id == _section);
        _fft = null;
        _host.Children.Clear();
        _host.Children.Add(_section switch
        {
            "keyer" => BuildKeyer(),
            "cw-reader" => BuildCwReader(),
            "signal" => BuildSignal(),
            "fft" => BuildFft(),
            _ => BuildMacros(),
        });
    }

    private Control BuildMacros()
    {
        // Built fresh on every visit: a control kept in a field cannot be added
        // to a second card, because the discarded card still parents it.
        var macroCall = Ui.Input(null, "Target call");
        macroCall.Width = 130;
        macroCall.TextChanged += (_, _) =>
        {
            var upper = (macroCall.Text ?? "").ToUpperInvariant();
            if (upper != macroCall.Text) macroCall.Text = upper;
        };

        var list = new StackPanel { Spacing = 6 };
        foreach (var macro in Vm.Macros)
        {
            var label = Ui.Input(macro.Label);
            label.Width = 140;
            label.TextChanged += (_, _) =>
            {
                macro.Label = label.Text ?? "";
                Vm.MarkChanged();
            };
            var text = Ui.Input(macro.Text);
            text.TextChanged += (_, _) =>
            {
                macro.Text = text.Text ?? "";
                Vm.MarkChanged();
            };
            var send = Ui.B("Send", () => _ = Vm.TransmitAsync(
                MacroText.Expand(macro.Text, Vm.Prefs, macroCall.Text ?? "")));
            send.IsEnabled = Vm.HasModem;
            var remove = Ui.B("Delete", () =>
            {
                Vm.Macros.Remove(macro);
                Vm.MarkChanged();
                ShowSection("macros");
            }, "link");
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("150,*,Auto,Auto") };
            row.Children.Add(label);
            Grid.SetColumn(text, 1);
            text.Margin = new Thickness(8, 0);
            row.Children.Add(text);
            Grid.SetColumn(send, 2);
            row.Children.Add(send);
            Grid.SetColumn(remove, 3);
            remove.Margin = new Thickness(8, 0, 0, 0);
            row.Children.Add(remove);
            list.Children.Add(row);
        }

        var add = Ui.B("Add macro", () =>
        {
            Vm.Macros.Add(new Macro
            {
                Id = MacroText.Uid("m"),
                Label = "New macro",
                Text = "{MYCALL} {CALL} K",
            });
            Vm.MarkChanged();
            ShowSection("macros");
        }, "primary");
        var note = Ui.T("Sending uses the current mode. With no modem the button stays disabled rather than " +
                        "sending a placeholder waveform.", "hint");
        var card = Ui.Card(Ui.V(12,
            Ui.SectionHeader("Macros", Ui.H(8, macroCall, Ui.Tag($"{Vm.Macros.Count} saved"))),
            list,
            Ui.H(8, add, note)));
        return card;
    }

    private Control BuildKeyer()
    {
        var text = Ui.Input("CQ CQ CQ DE " + (string.IsNullOrWhiteSpace(Vm.Prefs.Callsign) ? "N0CALL" : Vm.Prefs.Callsign));
        var wpm = 22.0;
        var tone = 700.0;
        var wpmValue = Ui.Mono($"{wpm:0} WPM", 10);
        var toneValue = Ui.Mono($"{tone:0} Hz", 10);
        var wpmSlider = Ui.Slider(5, 45, wpm, 1, value =>
        {
            wpm = value;
            wpmValue.Text = $"{value:0} WPM";
        });
        var toneSlider = Ui.Slider(400, 1200, tone, 10, value =>
        {
            tone = value;
            toneValue.Text = $"{value:0} Hz";
        });

        var play = Ui.B("Play sidetone", () =>
        {
            if (!ModeRegistry.TryGet("cw", out var cw)) return;
            var values = ModeParamValues.Defaults(cw);
            values["wpm"] = wpm;
            values["tone"] = tone;
            float[] samples;
            try
            {
                samples = cw.Encode(text.Text ?? "", values);
            }
            catch (Exception ex)
            {
                Vm.Error = "The keyer failed: " + ex.Message;
                return;
            }
            Vm.Error = "";
            _ = Vm.Audio.PlayAsync(samples, Vm.AudioSettings);
        }, "primary");
        var stop = Ui.B("Stop", () => Vm.Audio.StopPlayback());
        var wpmRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        wpmRow.Children.Add(wpmSlider);
        Grid.SetColumn(wpmValue, 1);
        wpmRow.Children.Add(wpmValue);
        var toneRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        toneRow.Children.Add(toneSlider);
        Grid.SetColumn(toneValue, 1);
        toneRow.Children.Add(toneValue);

        var card = Ui.Card(Ui.V(12,
            Ui.SectionHeader("CW keyer", Ui.Tag("local sidetone")),
            Ui.Field("Message", text),
            Ui.Field("Speed", wpmRow),
            Ui.Field("Sidetone", toneRow),
            Ui.H(8, play, stop),
            Ui.T("This generates audio in the workbench only. It does not assert PTT or key a transmitter; use " +
                 "the rig page to test the keying line.", "hint")));
        return card;
    }

    private Control BuildCwReader()
    {
        var output = Ui.Mono("", 13);
        output.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        var state = Ui.T("", "hint");
        var decode = Ui.B("Decode last 6 s", () =>
        {
            if (!ModeRegistry.TryGet("cw", out var cw)) return;
            var values = ModeParamValues.Defaults(cw);
            values["wpm"] = 22;
            var audio = Vm.Audio.Recent(6);
            var result = cw.Decode(audio, values);
            output.Text = string.IsNullOrWhiteSpace(result.Text)
                ? "No readable Morse in that window."
                : result.Text;
            state.Text = $"{audio.Length} samples · {(audio.Length / (double)AudioEngine.ModemRate):0.0} s · " +
                         (Vm.Listening ? "capture open" : "capture closed");
        }, "primary");
        var copy = Ui.B("Copy", () =>
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null) _ = clipboard.SetTextAsync(output.Text ?? "");
        }, "link");
        var card = Ui.Card(Ui.V(12,
            Ui.SectionHeader("CW reader", Ui.Tag("uses receive audio")),
            Ui.H(8, decode, copy),
            state,
            new Border
            {
                Background = Ui.Brush("#070A0E"),
                BorderBrush = Ui.LineBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14),
                MinHeight = 120,
                Child = output,
            },
            Ui.T("Press Listen on the operate page first, then decode. The reader uses the last six seconds of " +
                 "12 kHz audio; it does not retune the receiver.", "hint")));
        return card;
    }

    private Control BuildSignal()
    {
        var frequency = 1500.0;
        var level = 40.0;
        var seconds = 2.0;
        var freqValue = Ui.Mono("1500 Hz", 10);
        var levelValue = Ui.Mono("40%", 10);
        var secondsValue = Ui.Mono("2.0 s", 10);
        var freq = Ui.Slider(300, 2800, frequency, 10, value =>
        {
            frequency = value;
            freqValue.Text = $"{value:0} Hz";
        });
        var drive = Ui.Slider(0, 100, level, 1, value =>
        {
            level = value;
            levelValue.Text = $"{value:0}%";
        });
        var length = Ui.Slider(0.5, 10, seconds, 0.5, value =>
        {
            seconds = value;
            secondsValue.Text = $"{value:0.0} s";
        });
        Control Row(Slider slider, TextBlock value)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            row.Children.Add(slider);
            Grid.SetColumn(value, 1);
            row.Children.Add(value);
            return row;
        }
        var play = Ui.B("Play tone", () => Vm.Audio.PlayTone(frequency, seconds, level / 100, Vm.AudioSettings), "primary");
        var stop = Ui.B("Stop", () => Vm.Audio.StopPlayback());
        var card = Ui.Card(Ui.V(12,
            Ui.SectionHeader("Signal generator", Ui.Tag("output only")),
            Ui.Field("Frequency", Row(freq, freqValue)),
            Ui.Field("Level", Row(drive, levelValue)),
            Ui.Field("Duration", Row(length, secondsValue)),
            Ui.H(8, play, stop),
            Ui.T("A clean sine for checking levels, cables and the rig's audio input. It never transmits unless " +
                 "you key the rig yourself.", "hint")));
        return card;
    }

    private Control BuildFft()
    {
        _fft = new FftControl { Engine = Vm.Audio, Live = Vm.Listening, Height = 280 };
        var copy = Ui.B("Copy peak", () =>
        {
            var peak = Vm.Audio.PeakBin();
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null) _ = clipboard.SetTextAsync($"{peak.Hz:0} Hz at {peak.Db:0.0} dB");
        }, "link");
        var card = Ui.Card(Ui.V(10,
            Ui.SectionHeader("FFT analyser", Ui.H(8, Ui.Tag("0–3 kHz"), copy)),
            _fft,
            Ui.T("Measured from the receive ring buffer, not the transmit path. Press Listen to feed it.", "hint")));
        return card;
    }

    protected override void OnVmChanged()
    {
        if (_fft is not null) _fft.Live = Vm.Listening;
    }

    protected override void OnVmPropertyChanged(string? propertyName)
    {
        if (propertyName is nameof(WorkbenchViewModel.Listening) && _fft is not null)
            _fft.Live = Vm.Listening;
    }
}

