using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Baudwork.App.Services;

namespace Baudwork.App.Views;

public sealed class AudioPanel : UserControl
{
    private sealed record Choice(string Id, string Label)
    {
        public override string ToString() => Label;
    }

    private readonly WorkbenchViewModel _vm;
    private readonly ComboBox _input = new();
    private readonly ComboBox _output = new();
    private readonly ProgressBar _inMeter = Ui.Meter();
    private readonly ProgressBar _outMeter = Ui.Meter();
    private readonly TextBlock _status = Ui.T("", "hint mono");
    private readonly Slider _inputLevel;
    private readonly Slider _outputLevel;
    private readonly Slider _drive;
    private readonly Slider _zoom;
    private readonly ComboBox _rate;
    private readonly ComboBox _buffer;
    private readonly ComboBox _format;
    private readonly ComboBox _waterfall;
    private IReadOnlyList<AudioDeviceInfo> _devices = [];
    private bool _updating;

    public AudioPanel(WorkbenchViewModel vm)
    {
        _vm = vm;
        _inputLevel = Ui.Slider(0, 100, vm.AudioSettings.InputLevel, 1, value =>
        {
            if (_updating) return;
            _vm.UpdateAudio(a => a.InputLevel = value);
            _vm.Audio.SetInputLevel(value);
            Refresh();
        });
        _outputLevel = Ui.Slider(0, 100, vm.AudioSettings.OutputLevel, 1, value =>
        {
            if (_updating) return;
            _vm.UpdateAudio(a => a.OutputLevel = value);
        });
        _drive = Ui.Slider(0, 100, vm.AudioSettings.Drive, 1, value =>
        {
            if (_updating) return;
            _vm.UpdateAudio(a => a.Drive = value);
        });
        _zoom = Ui.Slider(1, 4, vm.AudioSettings.WaterfallZoom, 0.5, value =>
        {
            if (_updating) return;
            _vm.UpdateAudio(a => a.WaterfallZoom = value);
        });

        _rate = Ui.Select(["48000 Hz", "44100 Hz", "22050 Hz"],
            vm.AudioSettings.SampleRate == 22050 ? 2 : vm.AudioSettings.SampleRate == 44100 ? 1 : 0,
            index => { if (!_updating) _vm.UpdateAudio(a => a.SampleRate = index switch { 2 => 22050, 1 => 44100, _ => 48000 }); });
        _buffer = Ui.Select(["256 samples", "512 samples", "1024 samples", "2048 samples"],
            vm.AudioSettings.BufferSize switch { 256 => 0, 1024 => 2, 2048 => 3, _ => 1 },
            index => { if (!_updating) _vm.UpdateAudio(a => a.BufferSize = index switch { 0 => 256, 2 => 1024, 3 => 2048, _ => 512 }); });
        _format = Ui.Select(["WASAPI", "MME", "DirectSound"],
            vm.AudioSettings.Format == "mme" ? 1 : vm.AudioSettings.Format == "directsound" ? 2 : 0,
            index => { if (!_updating) _vm.UpdateAudio(a => a.Format = index switch { 1 => "mme", 2 => "directsound", _ => "wave" }); });
        _waterfall = Ui.Select(["On", "Off"], vm.AudioSettings.Waterfall ? 0 : 1,
            index => { if (!_updating) _vm.UpdateAudio(a => a.Waterfall = index == 0); });

        _input.SelectionChanged += (_, _) => SelectDevice(_input, true);
        _output.SelectionChanged += (_, _) => SelectDevice(_output, false);

        var content = new StackPanel { Spacing = 9 };
        var refresh = Ui.B("Refresh devices", RefreshDevices, "link");
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        header.Children.Add(Ui.T("Audio", "sectionTitle"));
        Grid.SetColumn(refresh, 1);
        header.Children.Add(refresh);
        content.Children.Add(header);
        content.Children.Add(Ui.Field("Input device (receive)", _input));
        content.Children.Add(MeteredField("Input level", _inputLevel, _inMeter));
        content.Children.Add(Ui.Field("Output device (transmit)", _output));
        content.Children.Add(MeteredField("Output level", _outputLevel, _outMeter));
        content.Children.Add(MeteredField("Drive (transmit gain)", _drive, null));
        content.Children.Add(TwoFields(
            Ui.Field("Sample rate", _rate),
            Ui.Field("Buffer", _buffer)));
        content.Children.Add(TwoFields(
            Ui.Field("Audio format", _format),
            Ui.Field("Waterfall", _waterfall)));
        content.Children.Add(MeteredField($"Waterfall zoom ×{vm.AudioSettings.WaterfallZoom:0.#}", _zoom, null));
        content.Children.Add(_status);
        content.Children.Add(Ui.T(
            "The native build talks WASAPI directly; exclusive output falls back to shared if the driver refuses it. " +
            "With no device, transmit is simulated so the modem path stays testable.", "hint"));
        Content = Ui.Card(content, "audio");
        RefreshDevices();
    }

    private Control MeteredField(string label, Slider slider, ProgressBar? meter)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        row.Children.Add(slider);
        var value = Ui.Mono("", 10);
        value.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(value, 1);
        row.Children.Add(value);
        slider.ValueChanged += (_, e) => value.Text = $"{Math.Round(e.NewValue)}%";
        value.Text = $"{Math.Round(slider.Value)}%";
        var panel = Ui.V(4, Ui.T(label.ToUpperInvariant(), "fieldLabel"), row);
        if (meter is not null) panel.Children.Add(meter);
        return panel;
    }

    private static Control TwoFields(Control a, Control b)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        a.Margin = new Thickness(0, 0, 5, 0);
        b.Margin = new Thickness(5, 0, 0, 0);
        grid.Children.Add(a);
        Grid.SetColumn(b, 1);
        grid.Children.Add(b);
        return grid;
    }

    private void RefreshDevices()
    {
        _devices = AudioEngine.Devices();
        var inputs = new List<Choice> { new("", "System default") };
        inputs.AddRange(_devices.Where(d => d.IsInput).Select(d => new Choice(d.Id, d.Label)));
        var outputs = new List<Choice> { new("", "System default") };
        outputs.AddRange(_devices.Where(d => !d.IsInput).Select(d => new Choice(d.Id, d.Label)));

        _updating = true;
        _input.ItemsSource = inputs;
        _output.ItemsSource = outputs;
        _input.SelectedIndex = Math.Max(0, inputs.FindIndex(c => c.Id == _vm.AudioSettings.InputDevice));
        _output.SelectedIndex = Math.Max(0, outputs.FindIndex(c => c.Id == _vm.AudioSettings.OutputDevice));
        _updating = false;
        Refresh();
    }

    private void SelectDevice(ComboBox combo, bool input)
    {
        if (_updating) return;
        var id = (combo.SelectedItem as Choice)?.Id ?? "";
        _vm.UpdateAudio(a =>
        {
            if (input) a.InputDevice = id;
            else a.OutputDevice = id;
        });
        if (input && _vm.Listening)
        {
            _ = _vm.ToggleListenAsync();
            _vm.Error = "Audio device changed. Press Listen again to reopen the capture.";
        }
    }

    private void Refresh()
    {
        _updating = true;
        try
        {
            _inputLevel.Value = _vm.AudioSettings.InputLevel;
            _outputLevel.Value = _vm.AudioSettings.OutputLevel;
            _drive.Value = _vm.AudioSettings.Drive;
            _zoom.Value = _vm.AudioSettings.WaterfallZoom;
            _status.Text = $"{(_vm.Listening ? $"Capture open · {_vm.HardwareRate} Hz" : "Capture closed")} · " +
                            $"SNR {_vm.Snr} dB · {_vm.AudioMode} · {_vm.AudioHealth}";
            _inMeter.Value = _vm.Level;
            _outMeter.Value = _vm.OutLevel;
        }
        finally
        {
            _updating = false;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _vm.PropertyChanged += OnPropertyChanged;
        _vm.Changed += OnChanged;
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _vm.PropertyChanged -= OnPropertyChanged;
        _vm.Changed -= OnChanged;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnChanged() => Avalonia.Threading.Dispatcher.UIThread.Post(Refresh);

    private void OnPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WorkbenchViewModel.Level) or nameof(WorkbenchViewModel.OutLevel)
            or nameof(WorkbenchViewModel.Snr) or nameof(WorkbenchViewModel.Listening)
            or nameof(WorkbenchViewModel.CaptureGaps) or nameof(WorkbenchViewModel.AudioHealth)
            or nameof(WorkbenchViewModel.AudioSettings))
            Avalonia.Threading.Dispatcher.UIThread.Post(Refresh);
    }
}
