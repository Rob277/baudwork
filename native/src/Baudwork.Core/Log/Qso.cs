namespace Baudwork.Core.Log;

/// <summary>One contact in the local log. Dates are stored and shown in UTC.</summary>
public sealed class Qso
{
    public string Id { get; set; } = string.Empty;
    public string Call { get; set; } = string.Empty;
    public string ModeId { get; set; } = "psk31";
    public string Band { get; set; } = "20m";
    public double FreqHz { get; set; }
    public DateTimeOffset Date { get; set; } = DateTimeOffset.UtcNow;
    public string RstSent { get; set; } = string.Empty;
    public string RstRcvd { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? Qth { get; set; }
    public string? Grid { get; set; }
    public string? Notes { get; set; }
    public string? TxPower { get; set; }
}

public sealed record AdifImport(IReadOnlyList<Qso> Qsos, int Skipped);
