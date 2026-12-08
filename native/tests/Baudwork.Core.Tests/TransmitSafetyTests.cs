using Baudwork.Core.Modes;
using Baudwork.Core.Radio;
using Xunit;

namespace Baudwork.Core.Tests;

public class TransmitSafetyTests
{
    [Fact]
    public void Ready_station_with_connected_cat_is_allowed()
    {
        var check = TransmitSafety.Check("N0CALL", true, true, PttMethod.Cat, CatProtocol.Kenwood, true);
        Assert.True(check.Ready);
        Assert.Equal("", check.Reason);
    }

    [Fact]
    public void Missing_callsign_blocks_before_audio()
    {
        var check = TransmitSafety.Check("", true, true, PttMethod.None, CatProtocol.Simulated, false);
        Assert.False(check.Ready);
        Assert.Contains("callsign", check.Reason);
    }

    [Fact]
    public void Malformed_callsign_is_rejected()
    {
        var check = TransmitSafety.Check("HELLO", true, true, PttMethod.None, CatProtocol.Simulated, false);
        Assert.False(check.Ready);
        Assert.Contains("look like", check.Reason);
    }

    [Fact]
    public void Catalogue_only_mode_is_rejected()
    {
        var check = TransmitSafety.Check("N0CALL", false, true, PttMethod.None, CatProtocol.Simulated, false);
        Assert.False(check.Ready);
        Assert.Contains("no modem", check.Reason);
    }

    [Fact]
    public void Empty_message_is_rejected()
    {
        var check = TransmitSafety.Check("N0CALL", true, false, PttMethod.None, CatProtocol.Simulated, false);
        Assert.False(check.Ready);
        Assert.Contains("nothing", check.Reason);
    }

    [Fact]
    public void Cat_ptt_requires_an_open_rig_link()
    {
        var check = TransmitSafety.Check("N0CALL", true, true, PttMethod.Cat, CatProtocol.Kenwood, false);
        Assert.False(check.Ready);
        Assert.Contains("Connect the rig", check.Reason);
    }

    [Fact]
    public void Manual_ptt_does_not_require_a_rig_link()
    {
        var check = TransmitSafety.Check("N0CALL", true, true, PttMethod.None, CatProtocol.Simulated, false);
        Assert.True(check.Ready);
    }

    [Fact]
    public void Icom_ptt_is_rejected_with_correct_guidance()
    {
        var cat = TransmitSafety.Check("N0CALL", true, true, PttMethod.Cat, CatProtocol.Icom, true);
        Assert.False(cat.Ready);
        Assert.Contains("rigctld", cat.Reason);

        var rts = TransmitSafety.Check("N0CALL", true, true, PttMethod.Rts, CatProtocol.Icom, true);
        Assert.False(rts.Ready);
        Assert.Contains("Simulated CAT", rts.Reason);
    }

    [Fact]
    public void Rts_ptt_cannot_ride_on_a_tcp_cat_link()
    {
        var check = TransmitSafety.Check("N0CALL", true, true, PttMethod.Rts, CatProtocol.Rigctld, true);
        Assert.False(check.Ready);
        Assert.Contains("serial", check.Reason);
    }

    [Fact]
    public void Gpio_ptt_is_rejected()
    {
        var check = TransmitSafety.Check("N0CALL", true, true, PttMethod.Gpio, CatProtocol.Simulated, false);
        Assert.False(check.Ready);
        Assert.Contains("GPIO", check.Reason);
    }
}
