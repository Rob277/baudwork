using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Baudwork.App.Services;
using Baudwork.App.Views;
using Baudwork.Core.Radio;

namespace Baudwork.App;

public sealed partial class MainWindow : Window
{
    private sealed record NavItem(string Label, Page Page, string? Anchor);

    private static readonly NavItem[][] NavGroups =
    [
        [new("Dashboard", Page.Home, null), new("Quick start", Page.Home, "quickstart"), new("Station status", Page.Home, "status")],
        [new("All modes", Page.Modes, null), new("Operate", Page.Operate, null)],
        [new("QSO log", Page.Log, null), new("ADIF export", Page.Log, "adif"), new("Search & filter", Page.Log, "filters")],
        [new("DX cluster", Page.Dx, null), new("Band map", Page.Dx, "bandmap"), new("Propagation", Page.Dx, "propagation")],
        [new("Rig control", Page.Rig, null), new("Audio setup", Page.Rig, "audio"), new("PTT config", Page.Rig, "ptt"), new("CAT manager", Page.Rig, "hamlib")],
        [new("Macros", Page.Tools, "macros"), new("Keyer", Page.Tools, "keyer"), new("CW reader", Page.Tools, "cw-reader"), new("Signal generator", Page.Tools, "signal"), new("FFT analyser", Page.Tools, "fft")],
        [new("Bench readiness", Page.Diagnostics, null), new("Report", Page.Diagnostics, "report"),
            new("On-air checklist", Page.Diagnostics, "checklist")],
        [new("Preferences", Page.Setup, null), new("Licence", Page.Setup, "licence"), new("Updates", Page.Setup, "updates")],
    ];
    private static readonly string[] NavTitles =
        ["Home", "Modes", "Log", "DX", "Rig", "Tools", "Diagnostics", "Setup"];

    private readonly WorkbenchViewModel _vm;
    private readonly Dictionary<Page, PageBase> _pages = new();
    private readonly List<(Page Page, string? Anchor, Button Button)> _navButtons = [];
    private readonly ContentControl _content = new();
    private readonly TextBlock _modeName = Ui.T("", "h2");
    private readonly TextBlock _frequency = Ui.Mono("", 14);
    private readonly TextBlock _band = Ui.T("", "hint mono");
    private readonly Button _error;
    private readonly Button _listen;
    private readonly Button _transmit;
    private readonly TextBlock _statusPtt = Ui.T("RX", "hint mono");
    private readonly TextBlock _statusMode = Ui.T("", "hint mono");
    private readonly TextBlock _statusFrequency = Ui.T("", "hint mono");
    private readonly TextBlock _statusSnr = Ui.T("", "hint mono");
    private readonly TextBlock _statusRig = Ui.T("", "hint mono");
    private readonly TextBlock _statusAudio = Ui.T("", "hint mono");
    private readonly TextBlock _utc = Ui.T("", "hint mono");
    private readonly ProgressBar _inMeter = Ui.Meter();
    private readonly ProgressBar _outMeter = Ui.Meter();
    private Page _current = Page.Home;
    private bool _closingForShutdown;
    private bool _shutdownComplete;

    public MainWindow(WorkbenchViewModel vm)
    {
        _vm = vm;
        Title = "Baudwork — HF digital workbench";
        Width = 1500;
        Height = 940;
        MinWidth = 1100;
        MinHeight = 700;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.Parse("#0A0D12"));
        try
        {
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Mica };
        }
        catch
        {
            // Mica is unavailable before Windows 11; the dark background is enough.
        }

        _error = Ui.B("", () => _vm.Error = "", "link");
        _error.IsVisible = false;
        _listen = Ui.B("Listen", () => _ = _vm.ToggleListenAsync());
        _transmit = Ui.B("Transmit", () =>
        {
            if (_vm.TxBusy || _vm.PttTesting) _vm.StopTransmit();
            else _ = _vm.TransmitAsync();
        }, "tx");

        _pages[Page.Home] = new HomePage(vm);
        _pages[Page.Modes] = new ModesPage(vm);
        _pages[Page.Operate] = new OperatePage(vm);
        _pages[Page.Log] = new LogPage(vm);
        _pages[Page.Dx] = new DxPage(vm);
        _pages[Page.Rig] = new RigPage(vm);
        _pages[Page.Tools] = new ToolsPage(vm);
        _pages[Page.Diagnostics] = new DiagnosticsPage(vm);
        _pages[Page.Setup] = new SetupPage(vm);

        Content = BuildShell();
        _vm.NavigationRequested += Navigate;
        _vm.PropertyChanged += OnVmPropertyChanged;
        _vm.Changed += OnVmChanged;
        _vm.ConfirmTransmit = message => ConfirmWindow.ShowAsync(this, message);
        Navigate(Page.Home, null);
        UpdateChrome();
        UpdateMeters();
        Closing += OnClosing;
        KeyDown += OnKeyDown;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        // Escape is the panic stop: it cancels the active transmission or PTT
        // test and lets the coordinator release PTT before the window changes.
        if (e.Key != Key.Escape) return;
        if (!_vm.TxBusy && !_vm.PttTesting) return;
        _vm.StopTransmit();
        e.Handled = true;
    }

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_shutdownComplete) return;
        // Hold the window open until the active transmission has released PTT
        // and the view model has stopped the audio and CAT links.
        e.Cancel = true;
        if (_closingForShutdown) return;
        _closingForShutdown = true;
        try
        {
            await _vm.ShutdownAsync();
        }
        catch (Exception ex)
        {
            _vm.Error = "Shutdown failed: " + ex.Message;
        }
        finally
        {
            _shutdownComplete = true;
            try
            {
                _vm.Dispose();
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Dispose failed: " + ex);
            }
            finally
            {
                Close();
            }
        }
    }

    private Control BuildShell()
    {
        var root = new Grid { ColumnDefinitions = new ColumnDefinitions("238,*") };
        root.Children.Add(BuildNav());

        var main = new Grid { RowDefinitions = new RowDefinitions("56,*,32") };
        main.Children.Add(BuildTopBar());
        Grid.SetRow(_content, 1);
        main.Children.Add(_content);
        var status = BuildStatusBar();
        Grid.SetRow(status, 2);
        main.Children.Add(status);
        Grid.SetColumn(main, 1);
        root.Children.Add(main);
        return root;
    }

    private Control BuildNav()
    {
        var brand = Ui.H(10);
        brand.Margin = new Thickness(16, 16, 16, 12);
        brand.Children.Add(new Border
        {
            Width = 9,
            Height = 9,
            CornerRadius = new CornerRadius(5),
            Background = Ui.AccentBrush,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        });
        brand.Children.Add(Ui.V(1,
            Ui.T("Baudwork", size: 15),
            Ui.T("HF DIGITAL WORKBENCH", "fieldLabel", 9)));

        var groups = new StackPanel { Spacing = 2 };
        for (var g = 0; g < NavGroups.Length; g++)
        {
            var group = new StackPanel { Spacing = 1, Margin = new Thickness(0, 13, 0, 0) };
            group.Children.Add(new TextBlock
            {
                Text = NavTitles[g].ToUpperInvariant(),
                FontSize = 9,
                Foreground = Ui.Brush("#546577"),
                Margin = new Thickness(10, 0, 0, 5),
            });
            foreach (var item in NavGroups[g])
            {
                var button = new Button
                {
                    Content = item.Label,
                    Classes = { "nav" },
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                };
                button.Click += (_, _) => _vm.Go(item.Page, item.Anchor);
                group.Children.Add(button);
                _navButtons.Add((item.Page, item.Anchor, button));
            }
            groups.Children.Add(group);
        }

        var scroll = new ScrollViewer
        {
            Content = groups,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        };
        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), Margin = new Thickness(16, 9) };
        footer.Children.Add(Ui.T($"{Baudwork.Core.Data.ModeCatalog.Totals.NativeTotal} with modems", "fieldLabel"));
        var listed = Ui.T($"{Baudwork.Core.Data.ModeCatalog.Totals.Total} modes listed", "fieldLabel");
        listed.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right;
        Grid.SetColumn(listed, 1);
        footer.Children.Add(listed);

        var navGrid = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        navGrid.Children.Add(brand);
        Grid.SetRow(scroll, 1);
        navGrid.Children.Add(scroll);
        var footerBorder = new Border
        {
            BorderBrush = Ui.LineBrush,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = footer,
        };
        Grid.SetRow(footerBorder, 2);
        navGrid.Children.Add(footerBorder);

        return new Border
        {
            Background = Ui.Brush("#080B10"),
            BorderBrush = Ui.LineBrush,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = navGrid,
        };
    }

    private Control BuildTopBar()
    {
        var dot = new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), Background = Ui.AccentBrush };
        var chip = new Button
        {
            Content = Ui.H(8, dot, _modeName, Ui.T("▾", "hint")),
            Classes = { "chip" },
            Padding = new Thickness(11, 6),
        };
        chip.Click += (_, _) => _ = ModePickerWindow.ShowAsync(this, _vm);

        var freqBox = new Border
        {
            Background = Ui.Panel2Bg,
            BorderBrush = Ui.LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(9, 4),
            Child = _frequency,
        };
        _band.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;

        var actions = Ui.H(8, _error, _listen, _transmit);
        actions.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        var bar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,*,Auto"),
            Margin = new Thickness(16, 0),
        };
        bar.Children.Add(chip);
        Grid.SetColumn(freqBox, 1);
        freqBox.Margin = new Thickness(9, 0);
        bar.Children.Add(freqBox);
        Grid.SetColumn(_band, 2);
        bar.Children.Add(_band);
        Grid.SetColumn(actions, 4);
        bar.Children.Add(actions);
        return new Border
        {
            Background = Ui.Brush("#090C11"),
            BorderBrush = Ui.LineBrush,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = bar,
        };
    }

    private Control BuildStatusBar()
    {
        _inMeter.Width = 42;
        _outMeter.Width = 42;
        _inMeter.Height = 3;
        _outMeter.Height = 3;
        var left = Ui.H(9, _utc, Sep(), _statusPtt, _statusMode, _statusFrequency, Ui.T("IN", "fieldLabel"),
            _inMeter, Ui.T("OUT", "fieldLabel"), _outMeter, _statusSnr);
        var right = Ui.H(10, _statusRig, _statusAudio);
        var bar = new DockPanel { Margin = new Thickness(14, 0) };
        DockPanel.SetDock(right, Dock.Right);
        bar.Children.Add(right);
        bar.Children.Add(left);
        return new Border
        {
            Background = Ui.Brush("#080B10"),
            BorderBrush = Ui.LineBrush,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = bar,
        };
    }

    private static Control Sep() => new Border { Width = 1, Height = 12, Background = Ui.LineBrush };

    private void Navigate(Page page, string? anchor)
    {
        _current = page;
        _content.Content = _pages[page];
        foreach (var (navPage, navAnchor, button) in _navButtons)
        {
            var active = navPage == page && (navAnchor == anchor || (anchor is null && navAnchor is null));
            Ui.SetClass(button, "on", active);
        }
        if (!string.IsNullOrWhiteSpace(anchor))
        {
            DispatcherTimer.RunOnce(() => _pages[page].ScrollTo(anchor), TimeSpan.FromMilliseconds(80));
        }
        if (page == Page.Tools && anchor is not null && _pages[Page.Tools] is ToolsPage tools)
            tools.ShowSection(anchor);
    }

    private void OnVmChanged()
        => Dispatcher.UIThread.Post(UpdateChrome);

    private void OnVmPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            switch (e.PropertyName)
            {
                case nameof(WorkbenchViewModel.Level):
                case nameof(WorkbenchViewModel.OutLevel):
                    UpdateMeters();
                    break;
                default:
                    UpdateChrome();
                    break;
            }
        });
    }

    private void UpdateMeters()
    {
        _inMeter.Value = _vm.Level;
        _outMeter.Value = _vm.OutLevel;
        _statusSnr.Text = _vm.Listening ? $"SNR {_vm.Snr} dB" : "SNR —";
    }

    private void UpdateChrome()
    {
        _modeName.Text = _vm.Mode.Name;
        _frequency.Text = Baudwork.Core.Radio.Frequency.FormatHz(_vm.DisplayHz) + " MHz";
        _band.Text = _vm.Band;
        _utc.Text = _vm.Utc;
        _listen.Content = _vm.Listening ? "Listening" : "Listen";
        Ui.SetClass(_listen, "on", _vm.Listening);
        var stopping = _vm.TxBusy || _vm.PttTesting;
        _transmit.Content = stopping ? "Stop" : "Transmit";
        _transmit.IsEnabled = stopping || _vm.CanTransmit;
        ToolTip.SetTip(_transmit, _vm.TxBlockReason);
        _error.IsVisible = _vm.HasError;
        _error.Content = _vm.HasError ? "⚠ " + _vm.Error : "";
        _statusPtt.Text = _vm.TxPending ? "WAIT" : _vm.PttActive ? "● TX" : "RX";
        _statusPtt.Foreground = _vm.PttActive ? Ui.DangerBrush : _vm.TxPending ? Ui.WarmBrush : Ui.MutedBrush;
        _statusMode.Text = $"{_vm.Mode.Name} · {_vm.Band}";
        _statusFrequency.Text = Baudwork.Core.Radio.Frequency.FormatHz(_vm.VfoMode == VfoMode.Dial ? _vm.DialHz : _vm.CenterHz);
        _statusRig.Text = _vm.RigConnected ? $"{_vm.Rig.Name} · {_vm.Rig.Cat}" : "No rig link";
        _statusRig.Foreground = _vm.RigConnected ? Ui.GoodBrush : Ui.MutedBrush;
        _statusAudio.Text = (_vm.Listening ? "AUDIO LIVE" : "AUDIO IDLE") + " · " +
                            (_vm.HasModem ? "MODEM OK" : "CATALOGUE") + " · " + _vm.AudioHealth;
        UpdateMeters();
    }

    public void StartScreenshot(string path, string? page)
    {
        if (!string.IsNullOrWhiteSpace(page) && Enum.TryParse<Page>(page, true, out var parsed))
            Navigate(parsed, null);
        DispatcherTimer.RunOnce(() =>
        {
            try
            {
                var width = Math.Max(1200, (int)Math.Round(Bounds.Width));
                var height = Math.Max(760, (int)Math.Round(Bounds.Height));
                var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
                bitmap.Render(this);
                bitmap.Save(path);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Screenshot failed: " + ex);
            }
            finally
            {
                Close();
            }
        }, TimeSpan.FromMilliseconds(1500));
    }
}
