using System.Net;
using System.Net.Sockets;
using Baudwork.App.Services;
using Baudwork.Core.Radio;
using Xunit;

namespace Baudwork.App.Tests;

public class WorkbenchSafetyTests
{
    [Fact]
    public void Missing_callsign_blocks_transmit_with_a_reason()
    {
        var state = new PersistedState();
        state.Prefs.Callsign = "";
        using var vm = new WorkbenchViewModel(state);

        Assert.False(vm.CanTransmit);
        Assert.Contains("callsign", vm.TxBlockReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Connecting_a_simulated_rig_unblocks_cat_ptt()
    {
        var state = new PersistedState();
        state.Prefs.Callsign = "N0CALL";
        state.Prefs.Grid = "FN31";
        using var vm = new WorkbenchViewModel(state);

        Assert.False(vm.CanTransmit);
        Assert.Contains("Connect the rig", vm.TxBlockReason);
        await vm.ConnectRigAsync();
        Assert.True(vm.CanTransmit, vm.TxBlockReason);
    }

    [Fact]
    public void Manual_ptt_allows_transmit_without_a_rig_link()
    {
        var state = new PersistedState();
        state.Prefs.Callsign = "N0CALL";
        state.Rig.Ptt = Baudwork.Core.Radio.PttMethod.None;
        using var vm = new WorkbenchViewModel(state);

        Assert.True(vm.CanTransmit, vm.TxBlockReason);
    }

    [Fact]
    public void Repeated_decode_log_click_does_not_duplicate_a_contact()
    {
        var state = new PersistedState();
        state.Prefs.Callsign = "N0CALL";
        state.Prefs.Grid = "FN31";
        using var vm = new WorkbenchViewModel(state);
        var message = new Baudwork.Core.Modes.DecodeMessage(
            "K1ABC N0CALL -10", FromCall: "K1ABC", ToCall: "N0CALL",
            At: DateTimeOffset.UtcNow);

        vm.LogDecode(message);
        vm.LogDecode(message);

        Assert.Single(vm.Qsos);
        Assert.Contains("already logged", vm.Error);
    }

    [Fact]
    public void A_rig_operation_blocks_transmit_until_it_finishes()
    {
        var state = new PersistedState();
        state.Prefs.Callsign = "N0CALL";
        state.Rig.Ptt = PttMethod.None;
        using var vm = new WorkbenchViewModel(state);

        vm.RigBusy = true;
        Assert.False(vm.CanTransmit);
        Assert.Contains("rig operation", vm.TxBlockReason, StringComparison.OrdinalIgnoreCase);

        vm.RigBusy = false;
        Assert.True(vm.CanTransmit, vm.TxBlockReason);

        vm.PttTesting = true;
        Assert.False(vm.CanTransmit);
        Assert.Contains("PTT test", vm.TxBlockReason);

        vm.PttTesting = false;
        Assert.True(vm.CanTransmit, vm.TxBlockReason);
    }

    [Fact]
    public async Task Readback_timeout_reconciles_the_rig_link()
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
            vm.Cat.ReadTimeout = TimeSpan.FromMilliseconds(100);

            await vm.ReadFrequencyFromRigAsync();

            Assert.False(vm.RigConnected);
            Assert.Contains("timed out", vm.RigMessage);
            await server.WaitAsync(TimeSpan.FromSeconds(2));
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public async Task Stop_transmit_cancels_a_ptt_test_and_releases_the_line()
    {
        var state = new PersistedState();
        state.Prefs.Callsign = "N0CALL";
        state.Rig.Ptt = Baudwork.Core.Radio.PttMethod.Cat;
        state.Rig.Cat = Baudwork.Core.Radio.CatProtocol.Simulated;
        using var vm = new WorkbenchViewModel(state);
        await vm.ConnectRigAsync();

        var test = vm.TestPttAsync();
        await WaitUntil(() => vm.PttTesting, TimeSpan.FromSeconds(1));
        vm.StopTransmit();
        await test.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.False(vm.PttTesting);
        Assert.True(vm.Cat.IsConnected);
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
