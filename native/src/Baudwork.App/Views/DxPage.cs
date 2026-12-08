using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Baudwork.Core.Data;
using Baudwork.App.Services;

namespace Baudwork.App.Views;

public sealed class DxPage : PageBase
{
    private TextBox _call = null!;
    private TextBox _freq = null!;
    private TextBox _comment = null!;
    private TextBox _host = null!;
    private TextBox _port = null!;
    private TextBox _login = null!;
    private ComboBox _auto = null!;
    private ComboBox _mode = null!;
    private StackPanel _rows = null!;
    private TextBlock _stored = null!;
    private TextBlock _feedStatus = null!;
    private Button _connect = null!;
    private readonly List<(Band Band, Canvas Canvas)> _strips = [];

    public DxPage(WorkbenchViewModel vm) : base(vm) => Rebuild();

    /// <summary>
    /// Created per build: controls cached from a previous build are still
    /// parented by the discarded tree and cannot be added again.
    /// </summary>
    private void CreateControls()
    {
        _call = Ui.Input(null, "K1ABC");
        _freq = Ui.Input("14.074");
        _comment = Ui.Input(null, "strong into the Pacific");
        _host = Ui.Input();
        _port = Ui.Input();
        _login = Ui.Input();
        _auto = Ui.Select(["On", "Off"], 0);
        _mode = Ui.Select(ModeCatalog.Infos.Where(m => m.Family != Core.Modes.ModeFamily.Picture)
            .Select(m => m.Name).ToList(), 0);
        _stored = Ui.Mono("", 10);
        _feedStatus = Ui.Mono("", 10.5);

        _call.TextChanged += (_, _) => _call.Text = (_call.Text ?? "").ToUpperInvariant();
        _host.Text = Vm.DxFeed.Host;
        _port.Text = Vm.DxFeed.Port.ToString();
        _login.Text = string.IsNullOrWhiteSpace(Vm.DxFeed.LoginCallsign)
            ? Vm.Prefs.Callsign
            : Vm.DxFeed.LoginCallsign;
        _auto.SelectedIndex = Vm.DxFeed.AutoReconnect ? 0 : 1;
    }

    protected override void Build()
    {
        CreateControls();
        PageStack.Children.Add(BuildHeader());
        PageStack.Children.Add(BuildInfo());
        PageStack.Children.Add(BuildForm());
        PageStack.Children.Add(BuildTable());
        PageStack.Children.Add(BuildBandMap());
        PageStack.Children.Add(BuildPropagation());
        Refresh();
    }

    private Control BuildHeader()
    {
        var left = Ui.V(3,
            Ui.T("DX", "eyebrow"),
            Ui.T("Spots and band map.", "h1"),
            Ui.T("Live DX cluster feed plus a local spot store and per-band map. Connect explicitly; nothing is opened automatically.", "lede"));
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(left);
        Grid.SetColumn(_stored, 1);
        grid.Children.Add(_stored);
        return grid;
    }

    private Control BuildInfo()
    {
        var fields = new WrapPanel { Orientation = Orientation.Horizontal };
        void Add(string label, Control control, double width)
        {
            var field = Ui.Field(label, control);
            field.Width = width;
            field.Margin = new Thickness(0, 0, 9, 9);
            fields.Children.Add(field);
        }
        Add("Cluster host", _host, 230);
        Add("Port", _port, 90);
        Add("Login callsign", _login, 135);
        Add("Reconnect", _auto, 100);

        _connect = Ui.B("Connect", () => _ = ConnectFeedAsync(), "primary");
        _connect.VerticalAlignment = VerticalAlignment.Bottom;
        _connect.Margin = new Thickness(0, 0, 0, 9);
        fields.Children.Add(_connect);

        var status = Ui.V(4,
            Ui.T("FEED STATUS", "fieldLabel"),
            _feedStatus);
        var content = Ui.V(8,
            Ui.T("Live DX cluster", "h2"),
            Ui.T("A DX Spider or AR-Cluster session. The client sends the login callsign, parses " +
                 "DX de … lines and stores only what it receives; no account or cloud service is involved.", "hint"),
            fields,
            status);
        return new Border { Classes = { "info" }, Child = content };
    }

    private async Task ConnectFeedAsync()
    {
        if (Vm.DxConnected)
        {
            await Vm.DisconnectDxAsync();
            Refresh();
            return;
        }

        if (!int.TryParse(_port.Text, out var port) || port is < 1 or > 65535)
        {
            Vm.Error = "The DX cluster port must be between 1 and 65535.";
            return;
        }
        if (string.IsNullOrWhiteSpace(_host.Text))
        {
            Vm.Error = "Enter a DX cluster host, for example dxc.k1ttt.net.";
            return;
        }
        if (string.IsNullOrWhiteSpace(_login.Text))
        {
            Vm.Error = "Enter your callsign; clusters use it as the login and reject anonymous sessions.";
            return;
        }

        Vm.UpdateDxFeed(feed =>
        {
            feed.Host = (_host.Text ?? "").Trim();
            feed.Port = port;
            feed.LoginCallsign = (_login.Text ?? "").Trim().ToUpperInvariant();
            feed.AutoReconnect = _auto.SelectedIndex == 0;
        });
        Vm.Error = "";
        await Vm.ConnectDxAsync();
        Refresh();
    }

    private Control BuildForm()
    {
        var fields = new WrapPanel { Orientation = Orientation.Horizontal };
        void Add(string label, Control control, double width)
        {
            var field = Ui.Field(label, control);
            field.Width = width;
            field.Margin = new Thickness(0, 0, 9, 9);
            fields.Children.Add(field);
        }
        Add("Call", _call, 140);
        Add("Frequency (MHz)", _freq, 150);
        Add("Mode", _mode, 150);
        Add("Comment", _comment, 300);
        var add = Ui.B("Add spot", AddSpot, "primary");
        add.VerticalAlignment = VerticalAlignment.Bottom;
        add.Margin = new Thickness(0, 0, 0, 9);
        fields.Children.Add(add);
        return Ui.Card(Ui.V(10, Ui.SectionHeader("Add a spot"), fields));
    }

    private Control BuildTable()
    {
        _rows = new StackPanel { Spacing = 0 };
        return Ui.Card(Ui.V(8, Ui.SectionHeader("Spots"), _rows), "tableCard");
    }

    private Control BuildBandMap()
    {
        _strips.Clear();
        var stack = new StackPanel { Spacing = 4 };
        foreach (var band in BandPlan.Bands)
        {
            var strip = new Border
            {
                Height = 22,
                Background = Ui.Brush("#0A1016"),
                BorderBrush = Ui.LineBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                ClipToBounds = true,
            };
            var canvas = new Canvas();
            strip.Child = canvas;
            canvas.SizeChanged += (_, _) => PositionMarkers(canvas);
            _strips.Add((band, canvas));
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("52,*,118") };
            row.Children.Add(Ui.Mono(band.Name, 10.5));
            Grid.SetColumn(strip, 1);
            row.Children.Add(strip);
            var edge = Ui.Mono($"{band.Low / 1_000_000.0:0.###}–{band.High / 1_000_000.0:0.###}", 9);
            edge.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(edge, 2);
            row.Children.Add(edge);
            stack.Children.Add(row);
        }
        var card = Ui.Card(Ui.V(10,
            Ui.SectionHeader("Band map", Ui.T("spot position inside each band", "hint")),
            stack,
            Ui.T("Spots outside these ranges are rejected rather than guessed.", "hint")));
        RegisterAnchor("bandmap", card);
        return card;
    }

    private Control BuildPropagation()
    {
        var left = Ui.V(5,
            Ui.T("WHAT MOVES HF", "sectionTitle"),
            Ui.T("F2-layer ionisation follows the solar cycle and the time of day. 40 and 80 m open after " +
                 "sunset; 20 m holds through the evening; 15 and 10 m need daylight and a decent solar flux.", "hint"),
            Ui.T("Grey-line paths along the terminator favour the low bands for a short window at sunrise and sunset.", "hint"));
        var right = Ui.V(5,
            Ui.T("NOT LIVE DATA", "sectionTitle"),
            Ui.T("This build has no solar or cluster feed, so no SFI, Kp or MUF numbers are shown rather than " +
                 "inventing them. Real indices need a data source such as NOAA SWPC.", "hint"),
            Ui.T("Reference only.", "hint"));
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        grid.Children.Add(left);
        right.Margin = new Thickness(24, 0, 0, 0);
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        var card = Ui.Card(Ui.V(10,
            Ui.SectionHeader("Propagation", Ui.Tag("reference only")),
            grid));
        RegisterAnchor("propagation", card);
        return card;
    }

    private void AddSpot()
    {
        var call = (_call.Text ?? "").Trim().ToUpperInvariant();
        var hz = Baudwork.Core.Radio.Frequency.ParseHz(_freq.Text ?? "");
        if (call.Length == 0 || hz is null)
        {
            Vm.Error = "A spot needs a callsign and a frequency.";
            return;
        }
        var band = BandPlan.ForFreq(hz.Value);
        if (band is null)
        {
            Vm.Error = "That frequency is outside the HF band plan this page knows.";
            return;
        }
        var dataModes = ModeCatalog.Infos.Where(m => m.Family != Core.Modes.ModeFamily.Picture).ToList();
        Vm.AddSpot(new Spot
        {
            Call = call,
            FreqHz = hz.Value,
            ModeId = dataModes[Math.Max(0, _mode.SelectedIndex)].Id,
            Band = band.Id,
            Spotter = string.IsNullOrWhiteSpace(Vm.Prefs.Callsign) ? "local" : Vm.Prefs.Callsign,
            Comment = (_comment.Text ?? "").Trim(),
            At = DateTimeOffset.UtcNow,
        });
        _call.Text = "";
        _comment.Text = "";
        Vm.Error = "";
        Refresh();
    }

    private void Refresh()
    {
        _stored.Text = $"{Vm.Spots.Count} stored";
        if (_connect is not null)
        {
            _connect.Content = Vm.DxBusy ? "Working…" : Vm.DxConnected ? "Disconnect" : "Connect";
            _connect.IsEnabled = !Vm.DxBusy;
        }
        if (_feedStatus is not null) _feedStatus.Text = Vm.DxStatus;
        _rows.Children.Clear();
        var sorted = Vm.Spots.OrderByDescending(s => s.At).Take(100).ToList();
        if (sorted.Count == 0)
        {
            _rows.Children.Add(Ui.Empty("No spots yet. Add one above, then watch it appear on the band map."));
        }
        else
        {
            _rows.Children.Add(Row(true, "UTC", "Call", "Frequency", "Mode", "Spotter", "Comment"));
            foreach (var spot in sorted)
                _rows.Children.Add(Row(false, spot.At.UtcDateTime.ToString("HH:mm"), spot.Call,
                    Baudwork.Core.Radio.Frequency.FormatHz(spot.FreqHz),
                    ModeCatalog.ById(spot.ModeId).Name, spot.Spotter,
                    string.IsNullOrWhiteSpace(spot.Comment) ? "—" : spot.Comment));
        }

        foreach (var (band, canvas) in _strips)
        {
            canvas.Children.Clear();
            foreach (var spot in Vm.Spots.Where(s => BandPlan.ForFreq(s.FreqHz)?.Id == band.Id))
            {
                var marker = new Button
                {
                    Content = spot.Call,
                    Width = 48,
                    Height = 18,
                    Padding = new Thickness(1),
                    FontSize = 8,
                    FontFamily = new Avalonia.Media.FontFamily("Consolas"),
                    Background = Ui.Brush("#0D1A1C"),
                    BorderBrush = Ui.Brush("#4A9A8C"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(3),
                    Tag = spot,
                };
                marker.Click += (_, _) =>
                {
                    Vm.SetMode(spot.ModeId, resetDial: false);
                    Vm.SetDialHz(spot.FreqHz);
                    Vm.Go(Page.Operate);
                };
                Canvas.SetTop(marker, 1);
                canvas.Children.Add(marker);
            }
            PositionMarkers(canvas);
        }
    }

    private static void PositionMarkers(Canvas canvas)
    {
        var width = canvas.Bounds.Width;
        if (width <= 1) return;
        foreach (var marker in canvas.Children.OfType<Button>())
        {
            if (marker.Tag is not Spot spot) continue;
            var band = BandPlan.ForFreq(spot.FreqHz);
            if (band is null) continue;
            var fraction = (spot.FreqHz - band.Low) / (double)(band.High - band.Low);
            var left = Math.Clamp(fraction * width - 24, 0, Math.Max(0, width - 48));
            Canvas.SetLeft(marker, left);
        }
    }

    private static Control Row(bool header, params string[] values)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("0.8*,1*,1.2*,1*,1*,1.6*") };
        for (var i = 0; i < values.Length; i++)
        {
            var text = header ? Ui.T(values[i].ToUpperInvariant(), "fieldLabel") : Ui.Mono(values[i], 10.5);
            if (!header && i == 1) text.FontWeight = Avalonia.Media.FontWeight.SemiBold;
            text.VerticalAlignment = VerticalAlignment.Center;
            text.Margin = new Thickness(0, 4);
            Grid.SetColumn(text, i);
            grid.Children.Add(text);
        }
        return new Border
        {
            BorderBrush = Ui.LineBrush,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(0, 3),
            Child = grid,
        };
    }

    protected override void OnVmChanged() => Refresh();

    protected override void OnVmPropertyChanged(string? propertyName)
    {
        if (propertyName is nameof(WorkbenchViewModel.DxStatus)
            or nameof(WorkbenchViewModel.DxConnected)
            or nameof(WorkbenchViewModel.DxBusy))
            Refresh();
    }
}
