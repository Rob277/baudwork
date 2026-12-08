using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Baudwork.Core.Data;
using Baudwork.Core.Radio;
using Baudwork.App.Services;

namespace Baudwork.App.Views;

public sealed class HomePage : PageBase
{
    private TextBlock _heroFrequency = null!;
    private TextBlock _heroTags = null!;
    private TextBlock _qsoCount = null!;
    private TextBlock _bookmarkCount = null!;
    private TextBlock _capture = null!;
    private TextBlock _rig = null!;
    private TextBlock _captureNote = null!;
    private TextBlock _rigNote = null!;
    private TextBlock _callsign = null!;
    private Button _listen = null!;
    private Button _operate = null!;
    private StackPanel _recent = null!;
    private StackPanel _bookmarks = null!;

    public HomePage(WorkbenchViewModel vm) : base(vm) => Rebuild();

    protected override void Build()
    {
        PageStack.Children.Add(BuildHeader());
        PageStack.Children.Add(BuildHero());
        var stats = BuildStats();
        RegisterAnchor("status", stats);
        PageStack.Children.Add(stats);
        PageStack.Children.Add(BuildQuickStart());
        PageStack.Children.Add(BuildTwoColumns());
        PageStack.Children.Add(BuildLimits());
        Refresh();
    }

    private Control BuildHeader()
    {
        var left = Ui.V(3,
            Ui.T("DASHBOARD", "eyebrow"),
            Ui.T("HF, all on one bench.", "h1"),
            Ui.T($"{ModeCatalog.Totals.Total} modes catalogued — {ModeCatalog.Totals.Data} data and " +
                  $"{ModeCatalog.Totals.Picture} picture, {ModeCatalog.Totals.NativeTotal} with working modems. " +
                  "Audio stays on this machine.", "lede"));
        _listen = Ui.B("Start listening", () => _ = Vm.ToggleListenAsync());
        _operate = Ui.B("Operate", () => Vm.Go(Page.Operate), "primary");
        var actions = Ui.H(8, _listen, _operate);
        actions.VerticalAlignment = VerticalAlignment.Bottom;
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(left);
        Grid.SetColumn(actions, 1);
        grid.Children.Add(actions);
        return grid;
    }

    private Control BuildHero()
    {
        _heroFrequency = Ui.Mono("14.070.000", 34);
        _heroFrequency.FontWeight = Avalonia.Media.FontWeight.SemiBold;
        _heroTags = Ui.T("", "hint mono");
        var left = Ui.V(5,
            Ui.T("ON THE DIAL", "eyebrow"),
            _heroFrequency,
            _heroTags);

        var steps = Ui.V(9);
        var labels = new[]
        {
            "Pick a mode and band",
            "Set the rig on the calling frequency",
            "Press Listen and watch the waterfall",
        };
        for (var i = 0; i < labels.Length; i++)
        {
            var number = new Border
            {
                Width = 18,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                BorderThickness = new Thickness(1),
                BorderBrush = Ui.Brush("#3A9A8C"),
                Child = new TextBlock
                {
                    Text = (i + 1).ToString(),
                    FontSize = 10,
                    Foreground = Ui.AccentBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
            steps.Children.Add(Ui.H(9, number, Ui.T(labels[i], "hint")));
        }

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("1.2*,1*") };
        grid.Children.Add(left);
        var right = new Border
        {
            BorderBrush = Ui.LineBrush,
            BorderThickness = new Thickness(1, 0, 0, 0),
            Padding = new Thickness(20, 0, 0, 0),
            Child = steps,
        };
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        return Ui.Card(grid);
    }

    private Control BuildStats()
    {
        _qsoCount = Ui.T("0", "big");
        _bookmarkCount = Ui.T("0", "big");
        _capture = Ui.T("Idle", "big");
        _rig = Ui.T("None", "big");
        _captureNote = Ui.Mono("", 10);
        _captureNote.Foreground = Ui.MutedBrush;
        _rigNote = Ui.Mono("", 10);
        _rigNote.Foreground = Ui.MutedBrush;

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*") };
        var cards = new[]
        {
            StatCard("QSOs logged", _qsoCount, Ui.B("Open log", () => Vm.Go(Page.Log), "link")),
            StatCard("Bookmarks", _bookmarkCount, Ui.B("Manage", () => Vm.Go(Page.Operate, "bookmarks"), "link")),
            StatCard("Capture", _capture, _captureNote),
            StatCard("Rig link", _rig, _rigNote),
        };
        for (var i = 0; i < cards.Length; i++)
        {
            cards[i].Margin = new Thickness(i == 0 ? 0 : 5, 0, i == cards.Length - 1 ? 0 : 5, 0);
            Grid.SetColumn(cards[i], i);
            grid.Children.Add(cards[i]);
        }
        return grid;
    }

    private static Border StatCard(string title, TextBlock value, Control extra)
        => new()
        {
            Classes = { "stat" },
            Child = Ui.V(4, Ui.T(title.ToUpperInvariant(), "fieldLabel"), value, extra),
        };

    private Control BuildQuickStart()
    {
        _callsign = Ui.T("", "hint");
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        head.Children.Add(Ui.SectionHeader("Quick start"));
        Grid.SetColumn(_callsign, 1);
        head.Children.Add(_callsign);

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), RowDefinitions = new RowDefinitions("Auto,Auto") };
        var steps = new[]
        {
            ("Set your station", "Add your callsign and grid in Setup. Macros use them for CQ and sign-off.",
                "Open preferences", (Action)(() => Vm.Go(Page.Setup))),
            ("Choose a band and mode", "The VFO panel carries per-band calling frequencies, so changing band lands you where the mode lives.",
                "Browse the mode catalogue", (Action)(() => Vm.Go(Page.Modes))),
            ("Patch rig audio", "Select the rig's USB codec as both input and output, then set drive so ALC stays out of the red.",
                "Audio setup", (Action)(() => Vm.Go(Page.Rig, "audio"))),
            ("Listen, then transmit", "Decode first. Transmit only when the waterfall is clear and the frequency is free.",
                null, null!),
        };
        for (var i = 0; i < steps.Length; i++)
        {
            var (title, text, link, action) = steps[i];
            var content = Ui.V(4, Ui.T(title), Ui.T(text, "hint"));
            if (link is not null) content.Children.Add(Ui.B(link, action, "link"));
            var border = new Border
            {
                Background = Ui.Panel2Bg,
                BorderBrush = Ui.LineBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12),
                Margin = new Thickness(i % 2 == 0 ? 0 : 5, 0, i % 2 == 0 ? 5 : 0, 6),
                Child = content,
            };
            Grid.SetColumn(border, i % 2);
            Grid.SetRow(border, i / 2);
            grid.Children.Add(border);
        }
        var card = Ui.Card(Ui.V(10, head, grid));
        RegisterAnchor("quickstart", card);
        return card;
    }

    private Control BuildTwoColumns()
    {
        _recent = new StackPanel { Spacing = 2 };
        _bookmarks = new StackPanel { Spacing = 2 };
        var recentCard = Ui.Card(Ui.V(8,
            Ui.SectionHeader("Recent QSOs", Ui.B("All contacts", () => Vm.Go(Page.Log), "link")),
            _recent));
        var bookmarkCard = Ui.Card(Ui.V(8,
            Ui.SectionHeader("Bookmarks", Ui.B("Open VFO", () => Vm.Go(Page.Operate, "bookmarks"), "link")),
            _bookmarks));
        recentCard.Margin = new Thickness(0, 0, 8, 0);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        grid.Children.Add(recentCard);
        Grid.SetColumn(bookmarkCard, 1);
        bookmarkCard.Margin = new Thickness(8, 0, 0, 0);
        grid.Children.Add(bookmarkCard);
        return grid;
    }

    private Control BuildLimits()
    {
        var content = Ui.V(6,
            Ui.SectionHeader("What this build can do", Ui.Tag("honest limits", "accent")),
            Ui.T("Working modems: CW, RTTY (45/75/wide), PSK31 through PSK1000, Olivia (4/125 to 32/1000), " +
                 "Feld Hell (80/122/245), the SSTV picture modes, and FT8/FT4 when the bundled ft8.dll loads. " +
                 "Everything else in the catalogue is listed with its real bandwidth, timing and ADIF mapping, " +
                 "but transmit is disabled until its modem exists. JS8Call, MT63 and the VARA modes still need " +
                 "their own decoders; no placeholder waveforms are generated.", "lede"));
        return Ui.Card(content);
    }

    private void Refresh()
    {
        if (_heroFrequency is null) return;
        _heroFrequency.Text = Frequency.FormatHz(Vm.DialHz);
        _heroTags.Text = $"{Vm.Mode.Name}  ·  {Vm.Band}  ·  {Vm.Mode.Bandwidth} Hz  ·  " +
                         (Vm.HasModem ? "modem ready" : "catalogue only");
        _qsoCount.Text = Vm.Qsos.Count.ToString();
        _bookmarkCount.Text = Vm.Bookmarks.Count.ToString();
        _capture.Text = Vm.Listening ? "Live" : "Idle";
        _captureNote.Text = $"{Vm.AudioSettings.SampleRate} Hz · {Vm.AudioSettings.BufferSize} smp";
        _rig.Text = Vm.RigConnected ? "Connected" : "None";
        _rigNote.Text = $"{Vm.Rig.Ptt.ToString().ToUpperInvariant()} PTT · {Vm.Rig.Cat}";
        _callsign.Text = $"Callsign {(string.IsNullOrWhiteSpace(Vm.Prefs.Callsign) ? "not set" : Vm.Prefs.Callsign)}";
        _listen.Content = Vm.Listening ? "Stop listening" : "Start listening";
        Ui.SetClass(_listen, "on", Vm.Listening);
        _operate.Content = "Operate " + Vm.Mode.Name;

        _recent.Children.Clear();
        var rows = Vm.Qsos.OrderByDescending(q => q.Date).Take(6).ToList();
        if (rows.Count == 0)
        {
            _recent.Children.Add(Ui.Empty("Nothing logged yet. Complete a contact, then add it from the log page."));
        }
        else
        {
            _recent.Children.Add(TableRow(true, "Call", "Mode", "Band", "UTC"));
            foreach (var q in rows)
                _recent.Children.Add(TableRow(false, q.Call, q.ModeId.ToUpperInvariant(), q.Band,
                    q.Date.UtcDateTime.ToString("yyyy-MM-dd HH:mm")));
        }

        _bookmarks.Children.Clear();
        if (Vm.Bookmarks.Count == 0)
        {
            _bookmarks.Children.Add(Ui.Empty("Save frequencies you return to — a net, a calling channel, a favourite beacon."));
        }
        else
        {
            foreach (var bookmark in Vm.Bookmarks.Take(6))
            {
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
                row.Children.Add(Ui.V(1, Ui.T(bookmark.Label), Ui.Mono($"{Frequency.FormatHz(bookmark.DialHz)} · {bookmark.Band}", 9.5)));
                var restore = Ui.B("Open", () => Vm.RestoreBookmark(bookmark), "link");
                Grid.SetColumn(restore, 1);
                row.Children.Add(restore);
                _bookmarks.Children.Add(row);
            }
        }
    }

    private static Control TableRow(bool header, params string[] values)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("1.2*,1*,0.7*,1.2*") };
        for (var i = 0; i < values.Length; i++)
        {
            var text = header
                ? Ui.T(values[i].ToUpperInvariant(), "fieldLabel")
                : Ui.Mono(values[i], 10.5);
            if (!header && i == 0) text.FontWeight = Avalonia.Media.FontWeight.SemiBold;
            text.Margin = new Thickness(0, 5);
            Grid.SetColumn(text, i);
            grid.Children.Add(text);
        }
        if (!header) grid.Children.Add(new Border { Height = 1, Background = Ui.LineBrush, VerticalAlignment = VerticalAlignment.Bottom, ZIndex = -1 });
        return grid;
    }

    protected override void OnVmChanged() => Refresh();

    protected override void OnVmPropertyChanged(string? propertyName)
    {
        if (propertyName is nameof(WorkbenchViewModel.Listening) or nameof(WorkbenchViewModel.RigConnected)
            or nameof(WorkbenchViewModel.DialHz) or nameof(WorkbenchViewModel.Mode))
            Refresh();
    }
}
