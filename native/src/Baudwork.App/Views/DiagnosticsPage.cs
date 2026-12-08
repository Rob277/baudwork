using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Baudwork.App.Services;

namespace Baudwork.App.Views;

public sealed class DiagnosticsPage : PageBase
{
    private Border _status = null!;
    private TextBlock _state = null!;
    private TextBlock _deviceState = null!;

    public DiagnosticsPage(WorkbenchViewModel vm) : base(vm) => Rebuild();

    protected override void Build()
    {
        PageStack.Children.Add(Ui.V(3,
            Ui.T("DIAGNOSTICS", "eyebrow"),
            Ui.T("Bench readiness.", "h1"),
            Ui.T($"Baudwork {Diagnostics.AppVersion}. Check the paths the app depends on, then export a report you can " +
                  "send after a test session. Nothing here opens a device, port or socket.", "lede")));

        PageStack.Children.Add(BuildStatus());
        PageStack.Children.Add(BuildReport());
        var checklist = BuildChecklist();
        RegisterAnchor("checklist", checklist);
        PageStack.Children.Add(checklist);
        Refresh();
    }

    private Control BuildStatus()
    {
        _status = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(14) };
        _state = Ui.T("", "h2");
        _deviceState = Ui.T("", "hint");
        var content = Ui.V(4, _state, _deviceState);
        _status.Child = content;
        return _status;
    }

    private Control BuildReport()
    {
        var export = Ui.B("Export bench report…", async () => await ExportAsync(), "primary");
        var refresh = Ui.B("Refresh", Refresh, "link");
        var card = Ui.Card(Ui.V(10,
            Ui.SectionHeader("Bench report", Ui.H(8, refresh, export)),
            Ui.T("The report records the build, station, rig, PTT and audio settings in force right now, plus a " +
                 "filled-in-the-blanks checklist for the on-air session. It never includes your log or Macros.", "hint")));
        RegisterAnchor("report", card);
        return card;
    }

    private static Control BuildChecklist()
    {
        var lines = new[]
        {
            ("1. PTT path", "Connect the real CAT/PTT path and use Test PTT (2 s). The rig must key and unkey."),
            ("2. Panic stop", "Press Stop PTT test or Escape while keyed. The rig must unkey immediately."),
            ("3. Dummy load", "Before any antenna check, transmit into a dummy load at the lowest usable power."),
            ("4. Slot timing", "Listening first. An on-air decode must appear at a plausible SNR before you transmit."),
            ("5. Shutdown", "Close the window during a transmission. The rig must not stay keyed."),
            ("6. Stop conditions", "A release that stays keyed, hot switching, or heavy ALC is a stop, not a UI bug."),
        };
        var list = new StackPanel { Spacing = 7 };
        foreach (var (title, text) in lines)
            list.Children.Add(Ui.V(2, Ui.T(title), Ui.T(text, "hint")));
        return Ui.Card(Ui.V(10, Ui.SectionHeader("On-air checklist"), list));
    }

    private void Refresh()
    {
        if (_state is null) return;
        var ft8 = Diagnostics.NativeFt8Loaded;
        var devices = AudioEngine.Devices();
        var inputs = devices.Count(d => d.IsInput);
        var outputs = devices.Count(d => !d.IsInput);
        _status.Background = Ui.Brush(ft8 ? "#0F2622" : "#2A1F14");
        _status.BorderBrush = Ui.Brush(ft8 ? "#2F7A6E" : "#7A5A2F");
        _status.BorderThickness = new Thickness(1);
        _state.Text = ft8
            ? "All compiled modems are available, including FT8 and FT4."
            : "FT8 and FT4 are disabled: the native bridge did not load. Audio, CW and the other modems still work.";
        _deviceState.Text = $"{inputs} input and {outputs} output device(s) visible · " +
                            $"{Diagnostics.AppVersion} · rig link {(Vm.RigConnected ? "open" : "closed")} · " +
                            (Vm.Listening ? "capture open" : "capture closed");
    }

    private async Task ExportAsync()
    {
        var top = TopLevel.GetTopLevel(this);
        if (top is null) return;
        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export bench report",
            SuggestedFileName = $"baudwork-bench-{DateTime.UtcNow:yyyy-MM-dd-HHmm}.md",
            DefaultExtension = "md",
            FileTypeChoices = [new FilePickerFileType("Markdown") { Patterns = ["*.md", "*.txt"] }],
        });
        if (file is null) return;
        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream);
        await writer.WriteAsync(Diagnostics.BuildReport(Vm));
        Vm.Error = "";
    }

    protected override void OnVmChanged() => Refresh();

    protected override void OnVmPropertyChanged(string? propertyName)
    {
        if (propertyName is nameof(WorkbenchViewModel.RigConnected) or nameof(WorkbenchViewModel.Listening))
            Refresh();
    }
}
