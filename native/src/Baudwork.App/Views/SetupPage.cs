using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Baudwork.Core.Data;
using Baudwork.Core.Log;
using Baudwork.Core.Modes;
using Baudwork.Core.Radio;
using Baudwork.App.Services;

namespace Baudwork.App.Views;

public sealed class SetupPage : PageBase
{
    private readonly List<ModeInfo> _dataModes = ModeCatalog.Infos.Where(m => m.Family != ModeFamily.Picture).ToList();
    private TextBox? _callsign;
    private TextBox? _grid;
    private CheckBox? _utc;
    private CheckBox? _confirm;
    private TextBlock? _saveState;
    private bool _updating;

    public SetupPage(WorkbenchViewModel vm) : base(vm) => Rebuild();

    protected override void Build()
    {
        PageStack.Children.Add(BuildHeader());
        PageStack.Children.Add(BuildPreferences());
        PageStack.Children.Add(BuildLicence());
        PageStack.Children.Add(BuildStorage());
        PageStack.Children.Add(BuildAbout());
    }

    private static Control BuildHeader()
        => Ui.V(3,
            Ui.T("SETUP", "eyebrow"),
            Ui.T("Station preferences.", "h1"),
            Ui.T("Everything here is local: no account, no telemetry, no cloud sync.", "lede"));

    private Control BuildPreferences()
    {
        // Everything is created per build. A control kept in a field would still
        // be parented by the discarded tree when ResetAsync rebuilds the page,
        // and re-adding it throws "The control already has a visual parent".
        var callsign = Ui.Input(Vm.Prefs.Callsign, "N0CALL");
        callsign.TextChanged += (_, _) =>
        {
            if (_updating) return;
            var upper = (callsign.Text ?? "").ToUpperInvariant();
            if (upper != callsign.Text) callsign.Text = upper;
            Vm.UpdatePrefs(p => p.Callsign = upper);
        };

        var grid = Ui.Input(Vm.Prefs.Grid, "IO91");
        grid.TextChanged += (_, _) =>
        {
            if (_updating) return;
            var upper = (grid.Text ?? "").ToUpperInvariant();
            if (upper != grid.Text) grid.Text = upper;
            Vm.UpdatePrefs(p => p.Grid = upper);
        };

        var defaultMode = Ui.Select(_dataModes.Select(m => m.Name).ToList(),
            Math.Max(0, _dataModes.FindIndex(m => m.Id == Vm.Prefs.DefaultModeId)),
            index =>
            {
                if (_updating || index < 0) return;
                Vm.UpdatePrefs(p => p.DefaultModeId = _dataModes[index].Id);
            });

        var defaultBand = Ui.Select(BandPlan.Bands.Select(b => b.Name).ToList(),
            Math.Max(0, BandPlan.Bands.ToList().FindIndex(b => b.Id == Vm.Prefs.DefaultBand)),
            index =>
            {
                if (_updating || index < 0) return;
                Vm.UpdatePrefs(p => p.DefaultBand = BandPlan.Bands[index].Id);
            });

        var vfo = Ui.Select(["Dial frequency", "Centre frequency"],
            Vm.Prefs.VfoMode == VfoMode.Center ? 1 : 0,
            index =>
            {
                if (_updating) return;
                Vm.UpdatePrefs(p => p.VfoMode = index == 1 ? VfoMode.Center : VfoMode.Dial);
            });

        var utc = new CheckBox { Content = "Show the clock and log times in UTC", IsChecked = Vm.Prefs.UtcClock };
        utc.IsCheckedChanged += (_, _) =>
        {
            if (!_updating) Vm.UpdatePrefs(p => p.UtcClock = utc.IsChecked != false);
        };

        var confirm = new CheckBox { Content = "Ask before every transmission", IsChecked = Vm.Prefs.ConfirmTransmit };
        confirm.IsCheckedChanged += (_, _) =>
        {
            if (!_updating) Vm.UpdatePrefs(p => p.ConfirmTransmit = confirm.IsChecked != false);
        };

        _callsign = callsign;
        _grid = grid;
        _utc = utc;
        _confirm = confirm;

        var fields = new WrapPanel { Orientation = Orientation.Horizontal };
        void Add(string label, Control control, double width)
        {
            var field = Ui.Field(label, control);
            field.Width = width;
            field.Margin = new Thickness(0, 0, 9, 10);
            fields.Children.Add(field);
        }
        Add("Callsign", callsign, 160);
        Add("Grid square", grid, 130);
        Add("Default mode", defaultMode, 180);
        Add("Default band", defaultBand, 140);
        Add("VFO readout", vfo, 160);
        var checks = Ui.V(6, utc, confirm);
        var card = Ui.Card(Ui.V(12,
            Ui.SectionHeader("Preferences"),
            fields,
            checks,
            Ui.T("Macros substitute {MYCALL} and {GRID}. The default mode and band are applied on a fresh start; " +
                 "changing them here does not retune the current session.", "hint")));
        return card;
    }

    private static Control BuildLicence()
    {
        var card = Ui.Card(Ui.V(10,
            Ui.SectionHeader("Licence and good practice", Ui.Tag("read this")),
            Ui.T("You are responsible for every transmission. Check your licence class, the band edges and the " +
                 "mode's permitted segments before pressing Transmit. Keep power low enough that the signal is " +
                 "clean; ALC movement usually means too much drive.", "lede"),
            Ui.T("The workbench will not stop you transmitting out of band — the frequency fields accept any value. " +
                 "Confirm transmit is available in preferences and is strongly recommended while testing.", "hint")));
        return card;
    }

    private Control BuildStorage()
    {
        var counts = Ui.T($"{Vm.Qsos.Count} contacts · {Vm.Bookmarks.Count} bookmarks · {Vm.Macros.Count} macros · " +
                          $"{Vm.Spots.Count} spots", "hint");
        var clearLog = Ui.B("Clear log", () => _ = ResetAsync("log",
            "Delete every contact in the log? Export first if you need them."), "danger");
        var clearBookmarks = Ui.B("Clear bookmarks", () => _ = ResetAsync("bookmarks",
            "Delete every saved frequency?"));
        var clearMacros = Ui.B("Reset macros", () => _ = ResetAsync("macros",
            "Replace your macros with the five defaults?"));

        var storage = Ui.Mono(StateStore.FilePath, 10.5);
        storage.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        var saveState = Ui.Mono(string.IsNullOrWhiteSpace(Vm.SaveStatus) ? Vm.StorageNote : Vm.SaveStatus, 10.5);
        saveState.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        _saveState = saveState;

        var card = Ui.Card(Ui.V(10,
            Ui.SectionHeader("Storage", Ui.Tag("local only")),
            counts,
            storage,
            saveState,
            Ui.H(8, clearLog, clearBookmarks, clearMacros),
            Ui.T("State is written to %LOCALAPPDATA%\\Baudwork\\state.json after changes, with a short debounce. " +
                 "The previous good file is kept as state.json.bak and is loaded if the primary file cannot be read. " +
                 "Closing the window flushes the latest state.", "hint")));
        RegisterAnchor("updates", card);
        return card;
    }

    private Control BuildAbout()
    {
        var card = Ui.Card(Ui.V(8,
            Ui.SectionHeader("About this build", Ui.Tag($"{Diagnostics.AppVersion} alpha", "accent")),
            Ui.T("Baudwork is a native Avalonia workbench for HF digital modes. The modem engine, band plan and " +
                 "mode catalogue are shared with the web reference implementation; the TypeScript round-trip " +
                 "tests are the parity oracle.", "lede"),
            Ui.T("No accounts, no analytics, no network calls. Audio goes straight to WASAPI and CAT opens only " +
                 "when you press Connect.", "hint"),
            Ui.T("Picture modes are listed in the catalogue and deliberately excluded from the data-mode counts.", "hint")));
        RegisterAnchor("licence", card);
        return card;
    }

    private async Task ResetAsync(string what, string message)
    {
        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null) return;
        if (!await ConfirmWindow.ShowAsync(owner, message)) return;
        Vm.ResetData(what);
        Rebuild();
    }

    protected override void OnVmChanged()
    {
        if (_callsign is null) return;
        _updating = true;
        try
        {
            if (!_callsign.IsFocused) _callsign.Text = Vm.Prefs.Callsign;
            if (_grid is { IsFocused: false }) _grid.Text = Vm.Prefs.Grid;
            if (_confirm is not null) _confirm.IsChecked = Vm.Prefs.ConfirmTransmit;
            if (_utc is not null) _utc.IsChecked = Vm.Prefs.UtcClock;
            if (_saveState is not null)
                _saveState.Text = string.IsNullOrWhiteSpace(Vm.SaveStatus) ? Vm.StorageNote : Vm.SaveStatus;
        }
        finally
        {
            _updating = false;
        }
    }

    protected override void OnVmPropertyChanged(string? propertyName)
    {
        if (propertyName == nameof(WorkbenchViewModel.SaveStatus) && _saveState is not null)
            _saveState.Text = string.IsNullOrWhiteSpace(Vm.SaveStatus) ? Vm.StorageNote : Vm.SaveStatus;
    }
}
