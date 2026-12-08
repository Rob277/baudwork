using Baudwork.Core.Modes;
using Xunit;

namespace Baudwork.Core.Tests;

public class Ft8MessageTests
{
    [Fact]
    public void Parses_a_cq_and_builds_an_answer()
    {
        var at = new DateTimeOffset(2026, 12, 6, 12, 0, 15, TimeSpan.Zero);
        var rows = Ft8Message.Parse("  2.3s  1500 Hz  -12 dB  CQ K1ABC FN42", "W9XYZ", at);

        var row = Assert.Single(rows);
        Assert.Equal("CQ K1ABC FN42", row.Text);
        Assert.Equal(2.3, row.TimeSeconds);
        Assert.Equal(1500, row.FrequencyHz);
        Assert.Equal(-12, row.SnrDb);
        Assert.Equal("K1ABC", row.FromCall);
        Assert.Equal("FN42", row.Grid);
        Assert.True(row.IsCq);
        Assert.Equal(new QsoReply("K1ABC", "K1ABC W9XYZ FN42"),
            Ft8Message.ReplyTo(row, "W9XYZ", "FN42"));
    }

    [Fact]
    public void Parses_an_addressed_report_and_replies_with_rr73_after_r_report()
    {
        var row = Assert.Single(Ft8Message.Parse(
            " 12.0s  1200 Hz   -8 dB  K1ABC W9XYZ R-10", "K1ABC"));

        Assert.Equal("K1ABC", row.ToCall);
        Assert.Equal("W9XYZ", row.FromCall);
        Assert.Equal("R-10", row.Report);
        Assert.False(row.IsComplete);
        Assert.Equal(new QsoReply("W9XYZ", "W9XYZ K1ABC RR73", Complete: true),
            Ft8Message.ReplyTo(row, "K1ABC", "FN42"));
    }

    [Fact]
    public void Completed_messages_have_no_reply()
    {
        var row = Assert.Single(Ft8Message.Parse(
            " 15.0s  900 Hz   -4 dB  K1ABC W9XYZ RR73", "K1ABC"));

        Assert.True(row.IsComplete);
        Assert.Null(Ft8Message.ReplyTo(row, "K1ABC", "FN42"));
    }

    [Fact]
    public void Non_ft8_decode_text_stays_a_plain_row()
    {
        var row = Assert.Single(Ft8Message.Parse("CQ CQ DE N0CALL K"));

        Assert.Equal("CQ CQ DE N0CALL K", row.Text);
        Assert.False(row.CanReply);
    }
}
