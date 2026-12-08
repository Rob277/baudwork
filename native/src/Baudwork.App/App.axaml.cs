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
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var vm = new WorkbenchViewModel(StateStore.Load());
            var window = new MainWindow(vm);
            desktop.MainWindow = window;
            if (Program.ScreenshotPath is { } path)
                window.Opened += (_, _) => window.StartScreenshot(path, Program.ScreenshotPage);
        }
        base.OnFrameworkInitializationCompleted();
    }
}
