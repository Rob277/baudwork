using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Baudwork.App.Services;

namespace Baudwork.App;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (Program.SelfTest) Program.AppendSelfTest("framework init");
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Endpoint enumeration takes about a second; fill the cache off the
            // UI thread so the first diagnostics or audio-page visit is instant.
            _ = System.Threading.Tasks.Task.Run(() => AudioEngine.Devices());

            var vm = new WorkbenchViewModel(StateStore.Load());
            var window = new MainWindow(vm);
            desktop.MainWindow = window;
            if (Program.ScreenshotPath is { } path)
                window.Opened += (_, _) => window.StartScreenshot(path, Program.ScreenshotPage);
            if (Program.SelfTest)
                window.Opened += (_, _) => _ = window.RunSelfTestAsync();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
