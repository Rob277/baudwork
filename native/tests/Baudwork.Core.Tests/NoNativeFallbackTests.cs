using System.Diagnostics;
using Xunit;

namespace Baudwork.Core.Tests;

public class NoNativeFallbackTests
{
    [Fact]
    public async Task FT8_and_FT4_are_catalogue_only_without_the_native_bridge()
    {
        var probeDirectory = Path.Combine(AppContext.BaseDirectory, "no-native");
        Assert.True(Directory.Exists(probeDirectory), $"Probe output missing at {probeDirectory}");
        Assert.Empty(Directory.GetFiles(probeDirectory, "ft8.dll", SearchOption.AllDirectories));

        var probe = Path.Combine(probeDirectory, "Baudwork.Core.NoNativeProbe.dll");
        Assert.True(File.Exists(probe), $"Probe executable missing at {probe}");

        var dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        if (string.IsNullOrWhiteSpace(dotnet)) dotnet = "dotnet";

        var start = new ProcessStartInfo(dotnet)
        {
            WorkingDirectory = probeDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(probe);

        using var process = Process.Start(start)
            ?? throw new InvalidOperationException("Could not start the no-native probe.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30)))
        {
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                throw new TimeoutException("The no-native probe timed out.");
            }
        }
        var output = await stdout;
        var errors = await stderr;

        Assert.True(process.ExitCode == 0,
            $"The no-native probe failed ({process.ExitCode}).\n{output}\n{errors}");
        Assert.Contains("available=false", output);
        Assert.Contains("ft8_registered=false", output);
        Assert.Contains("ft4_registered=false", output);
        Assert.Contains("ft8_availability=Catalog", output);
        Assert.Contains("ft4_availability=Catalog", output);
        Assert.Contains("ft8_transmit=false", output);
        Assert.Contains("ft4_transmit=false", output);
        Assert.Contains("native_total=29", output);
    }
}
