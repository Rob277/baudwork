using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Baudwork.Core.Data;
using Baudwork.Core.Modes;
using Baudwork.App.Services;

namespace Baudwork.App.Views;

public sealed class ModesPage : PageBase
{
    private static readonly (ModeFamily Family, string Name, string Blurb)[] Families =
    [
        (ModeFamily.Wsjtx, "WSJT-X family", "Timed weak-signal modes: fixed slots, machine decode."),
        (ModeFamily.Keyboard, "Keyboard modes", "The fldigi family — type and read, character by character."),
        (ModeFamily.Hell, "Hellschreiber", "Glyphs keyed as tones, readable by eye on the waterfall."),
        (ModeFamily.Chat, "JS8Call", "Keyboard chat and store-and-forward over the FT8 waveform."),
        (ModeFamily.Modern, "New 2025–26", "Recently adopted HF data modes."),
        (ModeFamily.Rx, "Receive only", "Modes with no transmit path in this build."),
        (ModeFamily.Picture, "Picture (extra)", "SSTV, outside the data-mode list but fully implemented here."),
    ];

    private StackPanel _body = null!;
    private TextBox _search = null!;
    private readonly List<(ModeFamily? Family, Button Button)> _chips = [];
    private TextBlock _count = null!;
    private ModeFamily? _family;
    private string _lastMode = "";

    public ModesPage(WorkbenchViewModel vm) : base(vm) => Rebuild();

    protected override void Build()
    {
        // Created per build; a control cached from the previous build is still
        // parented by the discarded tree and cannot be added again.
        _search = Ui.Input(null, "Search modes, e.g. Olivia or FT8");
        _search.Width = 300;
        _search.MinHeight = 34;
        _search.MaxHeight = 34;
        _search.VerticalAlignment = VerticalAlignment.Top;
        _search.Margin = new Thickness(0, 9, 0, 0);
        _search.TextChanged += (_, _) => Refresh();
        _count = Ui.Mono("", 10);
        _chips.Clear();

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var left = Ui.V(3,
            Ui.T("MODE CATALOGUE", "eyebrow"),
            Ui.T("Every mode, one list.", "h1"),
            Ui.T($"{ModeCatalog.Totals.Total} entries — {ModeCatalog.Totals.Data} data modes and " +
                  $"{ModeCatalog.Totals.Picture} picture modes, {ModeCatalog.Totals.NativeTotal} with working " +
                  "modems — from the WSJT-X family, fldigi's keyboard modes, JS8Call, VarAC and the receive-only modes.",
                "lede"));
        header.Children.Add(left);
        Grid.SetColumn(_search, 1);
        header.Children.Add(_search);
        PageStack.Children.Add(header);

        var chips = new WrapPanel { Orientation = Orientation.Horizontal };
        chips.Children.Add(Chip(null, "All"));
        Ui.SetClass(_chips[0].Button, "on", true);
        foreach (var family in Families) chips.Children.Add(Chip(family.Family, family.Name));
        var chipRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        chipRow.Children.Add(chips);
        Grid.SetColumn(_count, 1);
        chipRow.Children.Add(_count);
        PageStack.Children.Add(chipRow);
        _body = new StackPanel { Spacing = 12 };
        PageStack.Children.Add(_body);
    }

    private Button Chip(ModeFamily? family, string label)
    {
        var button = Ui.B(label, () =>
        {
            _family = family;
            foreach (var (key, chip) in _chips) Ui.SetClass(chip, "on", key == family);
            Refresh();
        }, "chip");
        _chips.Add((family, button));
        return button;
    }

    private void Refresh()
    {
        if (PageStack.Children.Count == 0) return;
        _count.Text = "";
        var query = (_search.Text ?? "").Trim().ToLowerInvariant();
        _body.Children.Clear();
        var shown = 0;
        foreach (var family in Families)
        {
            if (_family is not null && _family != family.Family) continue;
            var modes = ModeCatalog.Infos
                .Where(m => m.Family == family.Family)
                .Where(m => query.Length == 0 ||
                            $"{m.Name} {m.Summary} {m.Adif.Mode} {m.Adif.Submode}"
                                .ToLowerInvariant().Contains(query))
                .ToList();
            if (modes.Count == 0) continue;
            shown += modes.Count;
            var group = new StackPanel { Spacing = 8 };
            group.Children.Add(Ui.T(family.Name.ToUpperInvariant(), "eyebrow"));
            group.Children.Add(Ui.T(family.Blurb, "hint"));
            var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (var mode in modes) wrap.Children.Add(ModeCard(mode));
            group.Children.Add(wrap);
            _body.Children.Add(group);
        }
        if (shown == 0) _body.Children.Add(Ui.Empty($"No mode matches “{_search.Text}”."));
        _count.Text = $"{shown} shown";
    }

    private Control ModeCard(ModeInfo mode)
    {
        var availability = ModeCatalog.Availability(mode);
        var badge = availability switch
        {
            ModeAvailability.Native => Ui.Tag("modem", "accent"),
            ModeAvailability.Rx => Ui.Tag("receive only"),
            ModeAvailability.External => Ui.Tag("external", "warn"),
            _ => Ui.Tag("catalogue"),
        };
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        top.Children.Add(Ui.T(mode.Name));
        Grid.SetColumn(badge, 1);
        top.Children.Add(badge);

        var content = Ui.V(5,
            top,
            Ui.T(mode.Summary, "hint"),
            Ui.Mono($"{mode.Bandwidth} Hz{(mode.Baud > 0 ? $" · {mode.Baud:0.##} Bd" : "")}" +
                    (mode.SlotSeconds is { } slot ? $" · {slot} s slot" : ""), 10));
        var note = !string.IsNullOrWhiteSpace(mode.Note)
            ? mode.Note
            : mode.NativeId is not null && availability != ModeAvailability.Native
                ? "Native decoder unavailable: ft8.dll could not be loaded."
                : null;
        if (!string.IsNullOrWhiteSpace(note)) content.Children.Add(Ui.T(note, "hint"));

        var active = mode.Id == Vm.Mode.Id;
        var button = new Button
        {
            Content = content,
            Width = 266,
            Margin = new Thickness(0, 0, 8, 8),
            Padding = new Thickness(11),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Ui.Brush(active ? "#102A27" : "#0C1117"),
            BorderBrush = Ui.Brush(active ? "#3A9A8C" : "#1C232D"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
        };
        button.Click += (_, _) =>
        {
            Vm.SetMode(mode.Id);
            Vm.Go(Page.Operate);
        };
        return button;
    }

    protected override void OnVmChanged()
    {
        if (_lastMode == Vm.Mode.Id) return;
        _lastMode = Vm.Mode.Id;
        Refresh();
    }

    protected override void OnVmPropertyChanged(string? propertyName)
    {
        if (propertyName == nameof(WorkbenchViewModel.Mode)) Refresh();
    }
}
