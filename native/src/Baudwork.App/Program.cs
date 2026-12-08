using Avalonia;

namespace Baudwork.App;

internal static class Program
{
    public static string? ScreenshotPath { get; private set; }
    public static string? ScreenshotPage { get; private set; }
    public static bool SelfTest { get; private set; }

    [STAThread]
    public static void Main(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--screenshot" && i + 1 < args.Length) ScreenshotPath = args[++i];
            else if (args[i] == "--page" && i + 1 < args.Length) ScreenshotPage = args[++i];
            else if (args[i] == "--selftest") SelfTest = true;
        }
        if (SelfTest) AppendSelfTest("process entered Main");
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        if (SelfTest) AppendSelfTest("event loop exited");
    }

    internal static string SelfTestLog =>
        Path.Combine(AppContext.BaseDirectory, "baudwork-selftest.log");

    internal static void AppendSelfTest(string text)
    {
        try { File.AppendAllText(SelfTestLog, text + Environment.NewLine); }
        catch { /* diagnostics only */ }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
