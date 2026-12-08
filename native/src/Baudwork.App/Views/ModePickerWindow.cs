using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Baudwork.App.Services;
using Baudwork.Core.Data;
using Baudwork.Core.Modes;

namespace Baudwork.App.Views;

public sealed class ModePickerWindow : Window
{
    private readonly WorkbenchViewModel _vm;
    private readonly StackPanel _body = new() { Spacing = 4 };

    private ModePickerWindow(WorkbenchViewModel vm)
    {
        _vm = vm;
        Title = "Choose a mode";
        Width = 840;
        Height = 700;
        MinWidth = 620;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.Parse("#0C1118"));
        CanResize = false;

        var search = Ui.Input(null, "Search modes");
        search.TextChanged += (_, _) => Fill(search.Text ?? "");
        var close = Ui.B("Close", Close, "icon");
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        header.Children.Add(search);
        Grid.SetColumn(close, 1);
        close.Margin = new Thickness(8, 0, 0, 0);
        header.Children.Add(close);

        var footer = Ui.T(
            $"{ModeCatalog.Totals.Total} modes listed; {ModeCatalog.Totals.NativeTotal} have working modems. " +
            "“Modem” means this build can generate and decode the waveform. “Catalogue” entries carry real " +
            "timing and bandwidth but transmit is disabled rather than sending a placeholder signal.", "hint");
        footer.Margin = new Thickness(14, 10);
        var scroll = new ScrollViewer
        {
            Content = _body,
            Padding = new Thickness(8),
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        grid.Children.Add(new Border
        {
            BorderBrush = Ui.LineBrush,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(12),
            Child = header,
        });
        Grid.SetRow(scroll, 1);
        grid.Children.Add(scroll);
        var footerBorder = new Border
        {
            BorderBrush = Ui.LineBrush,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = footer,
        };
        Grid.SetRow(footerBorder, 2);
        grid.Children.Add(footerBorder);
        Content = grid;
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
        };
        Fill("");
    }

    public static async Task ShowAsync(Window owner, WorkbenchViewModel vm)
    {
        var window = new ModePickerWindow(vm);
        await window.ShowDialog(owner);
    }

    private void Fill(string query)
    {
        var q = query.Trim().ToLowerInvariant();
        _body.Children.Clear();
        var families = new[]
        {
            (ModeFamily.Wsjtx, "WSJT-X family"),
            (ModeFamily.Keyboard, "Keyboard modes"),
            (ModeFamily.Hell, "Hellschreiber"),
            (ModeFamily.Chat, "JS8Call"),
            (ModeFamily.Modern, "New 2025–26"),
            (ModeFamily.Rx, "Receive only"),
            (ModeFamily.Picture, "Picture (extra)"),
        };
        foreach (var (family, name) in families)
        {
            var modes = ModeCatalog.Infos
                .Where(m => m.Family == family)
                .Where(m => q.Length == 0 ||
                            $"{m.Name} {m.Summary} {m.Adif.Mode} {m.Adif.Submode}".ToLowerInvariant().Contains(q))
                .ToList();
            if (modes.Count == 0) continue;
            _body.Children.Add(new TextBlock
            {
                Text = name.ToUpperInvariant(),
                FontSize = 10,
                FontWeight = FontWeight.SemiBold,
                Foreground = Ui.AccentBrush,
                Margin = new Thickness(10, 14, 10, 4),
            });
            foreach (var mode in modes)
            {
                var availability = ModeCatalog.Availability(mode);
                var badge = availability == ModeAvailability.Native ? Ui.Tag("modem", "accent")
                    : availability == ModeAvailability.External ? Ui.Tag("external", "warn")
                    : availability == ModeAvailability.Rx ? Ui.Tag("receive")
                    : Ui.Tag("catalogue");
                var nameText = Ui.T(mode.Name);
                var summary = Ui.T(mode.Summary, "hint");
                var chips = Ui.H(4, Ui.Tag($"{mode.Bandwidth} Hz"),
                    Ui.Tag(mode.Baud > 0 ? $"{mode.Baud:0.##} Bd" : "frame"), badge);
                var content = new Grid { ColumnDefinitions = new ColumnDefinitions("138,*,Auto") };
                content.Children.Add(nameText);
                Grid.SetColumn(summary, 1);
                content.Children.Add(summary);
                Grid.SetColumn(chips, 2);
                content.Children.Add(chips);
                var button = new Button
                {
                    Content = content,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Background = mode.Id == _vm.Mode.Id ? Ui.Brush("#102A27") : Ui.Brush("#0C1118"),
                    BorderBrush = mode.Id == _vm.Mode.Id ? Ui.Brush("#3A9A8C") : Ui.Brush("#1C232D"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(11, 8),
                    Margin = new Thickness(6, 2),
                };
                button.Click += (_, _) =>
                {
                    _vm.SetMode(mode.Id);
                    _vm.Go(Page.Operate);
                    Close();
                };
                _body.Children.Add(button);
            }
        }
        if (_body.Children.Count == 0) _body.Children.Add(Ui.Empty($"No mode matches “{query}”."));
    }
}
