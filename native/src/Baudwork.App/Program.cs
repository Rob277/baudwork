using Avalonia;

namespace Baudwork.App;

internal static class Program
{
    public static string? ScreenshotPath { get; private set; }
    public static string? ScreenshotPage { get; private set; }

    [STAThread]
    public static void Main(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--screenshot" && i + 1 < args.Length) ScreenshotPath = args[++i];
            else if (args[i] == "--page" && i + 1 < args.Length) ScreenshotPage = args[++i];
        }
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
