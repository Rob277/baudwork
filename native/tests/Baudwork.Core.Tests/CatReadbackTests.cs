using System.Net;
using System.Net.Sockets;
using Baudwork.Core.Radio;
using Xunit;

namespace Baudwork.Core.Tests;

public class CatReadbackTests
{
    [Fact]
    public async Task Rigctld_readback_times_out_and_closes_the_link()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            using var reader = new StreamReader(client.GetStream());
            await reader.ReadLineAsync();
            await Task.Delay(500);
        });

        var link = new CatLink { ReadTimeout = TimeSpan.FromMilliseconds(100) };
        try
        {
            await link.ConnectAsync(new RigSettings(
                "simulated", PttMethod.Cat, CatProtocol.Rigctld, "", 19200,
                "127.0.0.1", port, 500));

            var started = DateTime.UtcNow;
            var hz = await link.ReadFrequencyAsync();

            Assert.Null(hz);
            Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(2));
            Assert.False(link.IsConnected);
            Assert.Contains("timed out", link.LastMessage);
            await server.WaitAsync(TimeSpan.FromSeconds(2));
        }
        finally
        {
            link.Dispose();
            listener.Stop();
        }
    }

    [Fact]
    public async Task Rigctld_reads_the_frequency_reply()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            using var reader = new StreamReader(client.GetStream());
            using var writer = new StreamWriter(client.GetStream()) { AutoFlush = true };
            Assert.Equal("f", await reader.ReadLineAsync());
            await writer.WriteLineAsync("14074000");
        });

        var link = new CatLink();
        try
        {
            await link.ConnectAsync(new RigSettings(
                "simulated", PttMethod.Cat, CatProtocol.Rigctld, "", 19200,
                "127.0.0.1", port, 500));

            var hz = await link.ReadFrequencyAsync();
            Assert.Equal(14_074_000, hz);
            await server.WaitAsync(TimeSpan.FromSeconds(2));
        }
        finally
        {
            link.Dispose();
            listener.Stop();
        }
    }
}
