using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Baudwork.Core.Data;
using Baudwork.Core.Modes;
using Baudwork.Core.Radio;
using Baudwork.App.Services;

namespace Baudwork.App.Views;

/// <summary>Frequency readout, band/mode selection, mode parameters and bookmarks.</summary>
public sealed class VfoPanel : UserControl
{
    private readonly WorkbenchViewModel _vm;
    private readonly TextBox _frequency;
    private readonly TextBlock _dialFact;
    private readonly TextBlock _centreFact;
    private readonly TextBlock _offsetFact;
    private readonly TextBlock _toneValue;
    private readonly ComboBox _band;
    private readonly ComboBox _mode;
    private readonly ComboBox _sibling;
    private readonly StackPanel _bookmarks;
    private readonly TextBox _bookmarkLabel;
    private readonly StackPanel _info;
    private readonly Button _disclosure;
    private readonly List<ModeInfo> _dataModes;
    private bool _updating;

    public VfoPanel(WorkbenchViewModel vm)
    {
        _vm = vm;
        _dataModes = ModeCatalog.Infos.Where(m => m.Family != ModeFamily.Picture).ToList();

        _frequency = Ui.Input(null, "14.070.000", mono: true);
        _frequency.FontSize = 24;
        _frequency.FontWeight = Avalonia.Media.FontWeight.SemiBold;
        _frequency.LostFocus += (_, _) => CommitFrequency();
        _frequency.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) CommitFrequency();
        };

        _dialFact = Ui.Mono("—", 10.5);
        _centreFact = Ui.Mono("—", 10.5);
        _offsetFact = Ui.Mono("—", 10.5);
        _toneValue = Ui.Mono("", 10.5);

        _band = Ui.Select(BandPlan.Bands.Select(b => b.Name).ToList(), 5, index =>
        {
            if (_updating) return;
            _vm.SetBand(BandPlan.Bands[index].Id);
        });

        _mode = Ui.Select(_dataModes.Select(m => m.Name).ToList(),
            _dataModes.FindIndex(m => m.Id == _vm.Mode.Id), index =>
            {
                if (_updating || index < 0) return;
                _vm.SetMode(_dataModes[index].Id);
            });

        _sibling = Ui.Select(["Choose a sibling format"], 0, index =>
        {
            if (_updating || index <= 0) return;
            var siblings = Siblings();
            if (index - 1 < siblings.Count) _vm.SetMode(siblings[index - 1].Id);
        });

        _bookmarks = new StackPanel { Spacing = 5 };
        _bookmarkLabel = Ui.Input(null, $"{_vm.Mode.Name} on {_vm.Band}");
        var save = Ui.B("Save", () =>
        {
            _vm.AddBookmark(_bookmarkLabel.Text ?? "");
            _bookmarkLabel.Text = "";
        }, "primary");
        save.FontSize = 11;
        var addRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        addRow.Children.Add(_bookmarkLabel);
        Grid.SetColumn(save, 1);
        addRow.Children.Add(save);

        _info = new StackPanel { Spacing = 4, IsVisible = false };
        _disclosure = Ui.B("Mode info +", () => _info.IsVisible = !_info.IsVisible, "link");

        var content = new StackPanel { Spacing = 11 };
        content.Children.Add(Header());
        content.Children.Add(_frequency);
        content.Children.Add(Nudges());
        content.Children.Add(Facts());
        content.Children.Add(Ui.Field("Band", _band));
        content.Children.Add(Ui.Field("Mode", _mode));
        content.Children.Add(Ui.Field("Band-mode (sub-mode)", _sibling));
        content.Children.Add(ToneRow());
        content.Children.Add(new Border { Height = 1, Background = Ui.LineBrush });
        content.Children.Add(Ui.SectionHeader("Bookmarks", Ui.Mono("", 10)));
        content.Children.Add(addRow);
        content.Children.Add(new ScrollViewer
        {
            Content = _bookmarks,
            MaxHeight = 180,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        });
        content.Children.Add(_disclosure);
        content.Children.Add(_info);
        content.Children.Add(Ui.T("Mode notes", "hint"));
        Content = Ui.Card(content);
        Refresh();
    }

    private Control Header()
    {
        var title = Ui.T("VFO", "sectionTitle");
        var dial = Ui.B("Dial", () => _vm.SetVfoMode(VfoMode.Dial), "chip");
        var centre = Ui.B("Centre", () => _vm.SetVfoMode(VfoMode.Center), "chip");
        dial.FontSize = 10;
        centre.FontSize = 10;
        var segment = Ui.H(4, dial, centre);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(title);
        Grid.SetColumn(segment, 1);
        grid.Children.Add(segment);
        return grid;
    }

    private Control Nudges()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*") };
        var steps = new (string Label, long Delta)[] { ("−1k", -1000), ("−100", -100), ("+100", 100), ("+1k", 1000) };
        for (var i = 0; i < steps.Length; i++)
        {
            var step = steps[i];
            var button = Ui.B(step.Label, () => _vm.SetDialHz(_vm.DialHz + step.Delta));
            button.FontFamily = new Avalonia.Media.FontFamily("Consolas");
            button.FontSize = 10.5;
            button.Margin = new Thickness(2);
            Grid.SetColumn(button, i);
            grid.Children.Add(button);
        }
        return grid;
    }

    private Control Facts()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*") };
        var labels = new[] { "Dial", "Centre", "Offset" };
        var values = new[] { _dialFact, _centreFact, _offsetFact };
        for (var i = 0; i < 3; i++)
        {
            var cell = Ui.V(3, Ui.T(labels[i].ToUpperInvariant(), "fieldLabel"), values[i]);
            Grid.SetColumn(cell, i);
            grid.Children.Add(cell);
        }
        return new Border
        {
            BorderBrush = Ui.LineBrush,
            BorderThickness = new Thickness(0, 1, 0, 1),
            Padding = new Thickness(0, 8),
            Child = grid,
        };
    }

    private Control ToneRow()
    {
        var slider = Ui.Slider(300, 2800, 1500, 5, value =>
        {
            if (_updating) return;
            _vm.SetParam("tone", value);
            _toneValue.Text = $"{Math.Round(value)} Hz";
        });
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        row.Children.Add(slider);
        Grid.SetColumn(_toneValue, 1);
        row.Children.Add(_toneValue);
        var panel = Ui.Field("Audio offset", row);
        panel.Name = "ToneRow";
        return panel;
    }

    private List<ModeInfo> Siblings()
    {
        var info = _vm.Mode;
        var stem = info.Name.StartsWith("PSK", StringComparison.Ordinal) ? "PSK"
            : info.Name.StartsWith("QPSK", StringComparison.Ordinal) ? "QPSK"
            : info.Name.StartsWith("8PSK", StringComparison.Ordinal) ? "8PSK"
            : info.Name.StartsWith("Olivia", StringComparison.Ordinal) ? "Olivia"
            : info.Name.Split(' ', '/')[0];
        return ModeCatalog.Infos
            .Where(m => m.Id != info.Id && m.Family == info.Family &&
                        m.Family != ModeFamily.Picture && m.Name.StartsWith(stem, StringComparison.Ordinal))
            .ToList();
    }

    private void CommitFrequency()
    {
        var parsed = Frequency.ParseHz(_frequency.Text ?? "");
        if (parsed is not null)
            _vm.SetDialHz(Frequency.DialFromDisplay(parsed.Value, _vm.Mode.OffsetHz, _vm.VfoMode));
        _frequency.Text = Frequency.FormatHz(_vm.DisplayHz);
    }

    private void Refresh()
    {
        _updating = true;
        try
        {
            if (!_frequency.IsFocused) _frequency.Text = Frequency.FormatHz(_vm.DisplayHz);
            _dialFact.Text = Frequency.FormatHz(_vm.DialHz);
            _centreFact.Text = Frequency.FormatHz(_vm.CenterHz);
            _offsetFact.Text = Frequency.OffsetLabel(_vm.Mode.OffsetHz);

            var bandIndex = BandPlan.Bands.ToList().FindIndex(b => b.Id == _vm.Band);
            if (bandIndex >= 0 && _band.SelectedIndex != bandIndex) _band.SelectedIndex = bandIndex;

            var modeIndex = _dataModes.FindIndex(m => m.Id == _vm.Mode.Id);
            if (modeIndex >= 0 && _mode.SelectedIndex != modeIndex) _mode.SelectedIndex = modeIndex;

            var siblings = Siblings();
            var options = new List<string> { "Choose a sibling format" };
            options.AddRange(siblings.Select(m => m.Name + (m.NativeId is null ? " (no modem)" : "")));
            _sibling.ItemsSource = options;
            _sibling.SelectedIndex = 0;
            _sibling.IsVisible = siblings.Count > 0;

            FindToneRow()?.SetValue(IsVisibleProperty, _vm.Modem is not null &&
                                                       _vm.Params.ContainsKey("tone"));
            if (_vm.Params.TryGetValue("tone", out var tone)) _toneValue.Text = $"{Math.Round(tone)} Hz";

            _bookmarks.Children.Clear();
            if (_vm.Bookmarks.Count == 0)
            {
                _bookmarks.Children.Add(Ui.T("Saved dial/centre frequencies appear here.", "hint"));
            }
            else
            {
                foreach (var bookmark in _vm.Bookmarks)
                {
                    var text = Ui.V(2,
                        Ui.T(bookmark.Label),
                        Ui.Mono($"{Frequency.FormatHz(bookmark.DialHz)} · {bookmark.ModeId.ToUpperInvariant()} · {bookmark.Band}", 9.5));
                    var restore = new Button
                    {
                        Content = text,
                        Background = null,
                        BorderThickness = new Thickness(0),
                        Padding = new Thickness(2),
                        HorizontalContentAlignment = HorizontalAlignment.Left,
                    };
                    restore.Click += (_, _) => _vm.RestoreBookmark(bookmark);
                    var remove = Ui.B("Remove", () => _vm.RemoveBookmark(bookmark.Id), "link");
                    var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
                    row.Children.Add(restore);
                    Grid.SetColumn(remove, 1);
                    row.Children.Add(remove);
                    _bookmarks.Children.Add(row);
                }
            }

            _info.Children.Clear();
            AddInfo("Mode", _vm.Mode.Name);
            AddInfo("Family", _vm.Mode.Family.ToString());
            AddInfo("Bandwidth", $"{_vm.Mode.Bandwidth} Hz");
            AddInfo("Baud", _vm.Mode.Baud > 0 ? _vm.Mode.Baud.ToString("0.##") : "frame");
            AddInfo("Slot", _vm.Mode.SlotSeconds is { } slot ? $"{slot} s" : "continuous");
            AddInfo("Offset", Frequency.OffsetLabel(_vm.Mode.OffsetHz));
            AddInfo("Modem", _vm.HasModem ? "built in" : "catalogued only");
            _disclosure.Content = _info.IsVisible ? "Mode info −" : "Mode info +";
        }
        finally
        {
            _updating = false;
        }
    }

    private Control? FindToneRow()
    {
        foreach (var child in ((StackPanel)((Border)Content!).Child!).Children)
            if (child is Control control && control.Name == "ToneRow") return control;
        return null;
    }

    private void AddInfo(string label, string value)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        grid.Children.Add(Ui.T(label, "hint"));
        var valueText = Ui.Mono(value, 10);
        valueText.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(valueText, 1);
        grid.Children.Add(valueText);
        _info.Children.Add(grid);
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _vm.Changed += OnChanged;
        _vm.PropertyChanged += OnPropertyChanged;
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        _vm.Changed -= OnChanged;
        _vm.PropertyChanged -= OnPropertyChanged;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnChanged() => Avalonia.Threading.Dispatcher.UIThread.Post(Refresh);

    private void OnPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WorkbenchViewModel.DisplayHz) or nameof(WorkbenchViewModel.Mode))
            Avalonia.Threading.Dispatcher.UIThread.Post(Refresh);
    }
}
