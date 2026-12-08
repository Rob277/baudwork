using System.Net;
using System.Net.Sockets;
using Baudwork.App.Services;
using Baudwork.Core.Radio;
using Xunit;

namespace Baudwork.App.Tests;

public class WorkbenchShutdownTests
{
    [Fact]
    public async Task Shutdown_releases_ptt_before_disconnecting_cat()
    {
        // A local rigctld stand-in records every command in the order it
        // arrives. Because the link is closed only after the key is released,
        // seeing "T 0" on the wire before end of stream proves the release
        // happened before the disconnect, without timing assumptions.
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var commands = new List<string>();

        string[] Sent()
        {
            lock (commands) return commands.ToArray();
        }

        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            using var reader = new StreamReader(client.GetStream());
            while (await reader.ReadLineAsync() is { } line)
            {
                lock (commands) commands.Add(line);
            }
        });

        var state = new PersistedState();
        state.Prefs.Callsign = "N0CALL";
        state.Rig.Cat = CatProtocol.Rigctld;
        state.Rig.Ptt = PttMethod.Cat;
        state.Rig.TcpHost = "127.0.0.1";
        state.Rig.TcpPort = port;
        using var vm = new WorkbenchViewModel(state);
        try
        {
            await vm.ConnectRigAsync();
            Assert.True(vm.RigConnected);

            var pttTest = vm.TestPttAsync();
            await WaitUntil(() => Sent().Contains("T 1"), TimeSpan.FromSeconds(2));

            await vm.ShutdownAsync().WaitAsync(TimeSpan.FromSeconds(2));
            await pttTest.WaitAsync(TimeSpan.FromSeconds(2));

            // The stand-in exits only when the CAT link is closed.
            await server.WaitAsync(TimeSpan.FromSeconds(2));

            var sent = Sent();
            Assert.Equal("T 1", sent[0]);
            Assert.Equal("T 0", sent[^1]);
            Assert.All(sent, command => Assert.StartsWith("T ", command));
            Assert.False(vm.Cat.IsConnected);
            Assert.False(vm.RigConnected);
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public async Task Shutdown_cancels_an_active_ptt_test_and_disconnects_cat()
    {
        var vm = new WorkbenchViewModel(new PersistedState());
        try
        {
            await vm.ConnectRigAsync();
            Assert.True(vm.RigConnected);

            var pttTest = vm.TestPttAsync();
            await WaitUntil(() => vm.PttTesting, TimeSpan.FromSeconds(1));

            Assert.True(vm.PttTesting);
            var shutdown = vm.ShutdownAsync();

            // Shutdown cancels the test and still waits for its PTT release
            // before disconnecting CAT. The point at which the canceled test
            // finishes is scheduler-dependent, so assert the final state
            // rather than a transient IsCompleted state.
            await pttTest.WaitAsync(TimeSpan.FromSeconds(2));
            await shutdown.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.False(vm.PttTesting);
            Assert.False(vm.Cat.IsConnected);
        }
        finally
        {
            vm.Dispose();
        }
    }

    private static async Task WaitUntil(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (!condition())
        {
            if (DateTime.UtcNow >= deadline) throw new TimeoutException("Condition was not met.");
            await Task.Delay(10);
        }
    }
}
