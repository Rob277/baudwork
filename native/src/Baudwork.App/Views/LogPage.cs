using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Baudwork.Core.Data;
using Baudwork.Core.Log;
using Baudwork.Core.Modes;
using Baudwork.App.Services;

namespace Baudwork.App.Views;

public sealed class LogPage : PageBase
{
    private TextBox _call = null!;
    private TextBox _rstSent = null!;
    private TextBox _rstRcvd = null!;
    private TextBox _name = null!;
    private TextBox _grid = null!;
    private TextBox _notes = null!;
    private TextBox _query = null!;
    private ComboBox _bandFilter = null!;
    private ComboBox _modeFilter = null!;
    private StackPanel _rows = null!;
    private TextBlock _title = null!;
    private TextBlock _shown = null!;

    public LogPage(WorkbenchViewModel vm) : base(vm) => Rebuild();

    /// <summary>Created per build so a rebuild never re-adds a parented control.</summary>
    private void CreateControls()
    {
        _call = Ui.Input(null, "N0CALL");
        _rstSent = Ui.Input("599");
        _rstRcvd = Ui.Input("599");
        _name = Ui.Input();
        _grid = Ui.Input();
        _notes = Ui.Input();
        _title = Ui.T("0 contacts.", "h1");
        _shown = Ui.Mono("", 10);
        _query = Ui.Input(null, "Search callsign, name, grid or notes");
        _bandFilter = Ui.Select(["All bands", .. BandPlan.Bands.Select(b => b.Name)], 0, _ => FillTable());
        _modeFilter = Ui.Select(["All modes", .. ModeCatalog.Infos.Where(m => m.Family != ModeFamily.Picture).Select(m => m.Name)], 0, _ => FillTable());
        _query.TextChanged += (_, _) => FillTable();
    }

    protected override void Build()
    {
        CreateControls();
        PageStack.Children.Add(BuildHeader());
        PageStack.Children.Add(BuildForm());
        PageStack.Children.Add(BuildFilters());
        PageStack.Children.Add(BuildTable());
        PageStack.Children.Add(Ui.T(
            "ADIF fields written: CALL, QSO_DATE, TIME_ON, BAND, FREQ, MODE, SUBMODE, RST_SENT, RST_RCVD, " +
            "NAME, QTH, GRIDSQUARE, NOTES, TX_PWR, STATION_CALLSIGN.", "hint"));
        FillTable();
    }

    private Control BuildHeader()
    {
        var left = Ui.V(3,
            Ui.T("LOG", "eyebrow"),
            _title,
            Ui.T("Stored on this machine. Export any time as ADIF for LoTW, eQSL or your main logger.", "lede"));
        var export = Ui.B("Export ADIF", async () => await ExportAsync());
        var import = Ui.B("Import ADIF", async () => await ImportAsync());
        var actions = Ui.H(8, export, import);
        actions.VerticalAlignment = VerticalAlignment.Bottom;
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(left);
        Grid.SetColumn(actions, 1);
        grid.Children.Add(actions);
        RegisterAnchor("adif", actions);
        return grid;
    }

    private Control BuildForm()
    {
        _call.TextChanged += (_, _) => _call.Text = (_call.Text ?? "").ToUpperInvariant();
        _grid.TextChanged += (_, _) => _grid.Text = (_grid.Text ?? "").ToUpperInvariant();
        var fields = new WrapPanel { Orientation = Orientation.Horizontal };
        void Add(string label, Control control, double width)
        {
            var field = Ui.Field(label, control);
            field.Width = width;
            field.Margin = new Thickness(0, 0, 9, 9);
            fields.Children.Add(field);
        }
        Add("Callsign *", _call, 140);
        Add("RST sent", _rstSent, 90);
        Add("RST received", _rstRcvd, 90);
        Add("Name", _name, 140);
        Add("Grid", _grid, 110);
        Add("Notes", _notes, 320);
        var add = Ui.B("Log contact", AddContact, "primary");
        add.VerticalAlignment = VerticalAlignment.Bottom;
        add.Margin = new Thickness(0, 0, 0, 9);
        fields.Children.Add(add);
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        head.Children.Add(Ui.SectionHeader("Add a contact"));
        var context = Ui.Mono("", 10);
        context.Text = $"{Vm.Mode.Name} · {Vm.Band} · {Baudwork.Core.Radio.Frequency.FormatHz(Vm.DialHz)}";
        Grid.SetColumn(context, 1);
        head.Children.Add(context);
        return Ui.Card(Ui.V(10, head, fields));
    }

    private Control BuildFilters()
    {
        var row = new WrapPanel { Orientation = Orientation.Horizontal };
        _query.Width = 300;
        _query.Margin = new Thickness(0, 0, 8, 0);
        _bandFilter.Margin = new Thickness(0, 0, 8, 0);
        row.Children.Add(_query);
        row.Children.Add(_bandFilter);
        row.Children.Add(_modeFilter);
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        head.Children.Add(Ui.SectionHeader("Search & filter"));
        Grid.SetColumn(_shown, 1);
        head.Children.Add(_shown);
        var card = Ui.Card(Ui.V(10, head, row));
        RegisterAnchor("filters", card);
        return card;
    }

    private Control BuildTable()
    {
        _rows = new StackPanel { Spacing = 0 };
        var card = Ui.Card(_rows, "tableCard");
        RegisterAnchor("log-table", card);
        return card;
    }

    private void AddContact()
    {
        var call = (_call.Text ?? "").Trim().ToUpperInvariant();
        if (call.Length == 0)
        {
            Vm.Error = "A contact needs a callsign.";
            return;
        }
        Vm.AddQso(new Qso
        {
            Call = call,
            ModeId = Vm.Mode.Id,
            Band = Vm.Band,
            FreqHz = Vm.DialHz,
            Date = DateTimeOffset.UtcNow,
            RstSent = _rstSent.Text ?? "",
            RstRcvd = _rstRcvd.Text ?? "",
            Name = string.IsNullOrWhiteSpace(_name.Text) ? null : _name.Text.Trim(),
            Grid = string.IsNullOrWhiteSpace(_grid.Text) ? null : _grid.Text.Trim().ToUpperInvariant(),
            Notes = string.IsNullOrWhiteSpace(_notes.Text) ? null : _notes.Text.Trim(),
        });
        _call.Text = "";
        _name.Text = "";
        _grid.Text = "";
        _notes.Text = "";
        _rstSent.Text = "599";
        _rstRcvd.Text = "599";
        Vm.Error = "";
        FillTable();
    }

    private async Task ExportAsync()
    {
        var top = TopLevel.GetTopLevel(this);
        if (top is null) return;
        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export ADIF",
            SuggestedFileName = $"baudwork-{DateTime.UtcNow:yyyy-MM-dd}.adi",
            DefaultExtension = "adi",
            FileTypeChoices =
            [
                new FilePickerFileType("ADIF") { Patterns = ["*.adi", "*.adif"] },
            ],
        });
        if (file is null) return;
        var text = Adif.ToAdif(Vm.Qsos.OrderBy(q => q.Date), Vm.Prefs.Callsign);
        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream);
        await writer.WriteAsync(text);
        Vm.Error = "";
    }

    private async Task ImportAsync()
    {
        var top = TopLevel.GetTopLevel(this);
        if (top is null) return;
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import ADIF",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("ADIF") { Patterns = ["*.adi", "*.adif", "*.txt"] },
            ],
        });
        if (files.Count == 0) return;
        try
        {
            await using var stream = await files[0].OpenReadAsync();
            using var reader = new StreamReader(stream);
            var result = Adif.FromAdif(await reader.ReadToEndAsync());
            if (result.Qsos.Count == 0)
            {
                Vm.Error = "No ADIF records with a CALL field were found in that file.";
                return;
            }
            Vm.ImportQsos(result.Qsos);
            Vm.Error = result.Skipped > 0
                ? $"Imported {result.Qsos.Count} contacts; skipped {result.Skipped} without a callsign."
                : "";
            FillTable();
        }
        catch
        {
            Vm.Error = "That file could not be read as ADIF.";
        }
    }

    private void FillTable()
    {
        if (_rows is null) return;
        _title.Text = $"{Vm.Qsos.Count} contact{(Vm.Qsos.Count == 1 ? "" : "s")}.";
        var query = (_query.Text ?? "").Trim().ToLowerInvariant();
        var band = _bandFilter.SelectedIndex > 0 ? BandPlan.Bands[_bandFilter.SelectedIndex - 1].Id : null;
        var modeIndex = _modeFilter.SelectedIndex;
        var dataModes = ModeCatalog.Infos.Where(m => m.Family != ModeFamily.Picture).ToList();
        var mode = modeIndex > 0 ? dataModes[modeIndex - 1].Id : null;

        var rows = Vm.Qsos
            .Where(q => band is null || q.Band == band)
            .Where(q => mode is null || q.ModeId == mode)
            .Where(q => query.Length == 0 ||
                        $"{q.Call} {q.Name} {q.Grid} {q.ModeId} {q.Notes}".ToLowerInvariant().Contains(query))
            .OrderByDescending(q => q.Date)
            .ToList();
        _shown.Text = $"{rows.Count} shown";
        _rows.Children.Clear();
        if (rows.Count == 0)
        {
            _rows.Children.Add(Ui.Empty(Vm.Qsos.Count == 0
                ? "The log is empty. Add a contact above after your next QSO."
                : "No contact matches these filters."));
            return;
        }

        _rows.Children.Add(Row(true, "Date (UTC)", "Call", "Mode", "Band", "Frequency", "RST", "Name / grid", ""));
        foreach (var q in rows)
        {
            var delete = Ui.B("Delete", () => Vm.RemoveQso(q.Id), "link");
            _rows.Children.Add(Row(false,
                q.Date.UtcDateTime.ToString("yyyy-MM-dd HH:mm"),
                q.Call,
                ModeCatalog.ById(q.ModeId).Name,
                BandPlan.ById(q.Band).Name,
                Baudwork.Core.Radio.Frequency.FormatHz(q.FreqHz),
                $"{q.RstSent}/{q.RstRcvd}",
                string.Join(" · ", new[] { q.Name, q.Grid }.Where(s => !string.IsNullOrWhiteSpace(s))),
                "", delete));
        }
    }

    private static Control Row(bool header, params object[] values)
    {
        var delete = values.Length > 0 && values[^1] is Button button ? button : null;
        var cells = delete is null ? values : values[..^1];
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("1.35*,0.9*,1*,0.6*,1.1*,0.7*,1.2*,0.7*"),
            Margin = new Thickness(0, 3),
        };
        for (var i = 0; i < cells.Length; i++)
        {
            var text = header
                ? Ui.T(cells[i].ToString()!.ToUpperInvariant(), "fieldLabel")
                : Ui.Mono(cells[i].ToString() ?? "", 10.5);
            if (!header && i == 1) text.FontWeight = Avalonia.Media.FontWeight.SemiBold;
            text.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(text, i);
            grid.Children.Add(text);
        }
        if (delete is not null)
        {
            Grid.SetColumn(delete, 7);
            delete.HorizontalAlignment = HorizontalAlignment.Right;
            grid.Children.Add(delete);
        }
        return new Border
        {
            BorderBrush = Ui.LineBrush,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(0, 5),
            Child = grid,
        };
    }

    protected override void OnVmChanged() => FillTable();
}
