using Baudwork.Core.Radio;

namespace Baudwork.Core.Modes;

/// <summary>The reason a transmission may or may not be started.</summary>
public sealed record TransmitReadiness(bool Ready, string Reason = "")
{
    public static readonly TransmitReadiness Allowed = new(true);

    public static TransmitReadiness Blocked(string reason) => new(false, reason);
}

/// <summary>
/// Station and hardware checks that must pass before the workbench keys a
/// transmitter. These are deliberately conservative: a missing callsign or
/// unopened PTT path is caught before audio is prepared, rather than after a
/// failed attempt at the UTC boundary.
/// </summary>
public static class TransmitSafety
{
    public static TransmitReadiness Check(
        string? callsign,
        bool hasModem,
        bool payloadPresent,
        PttMethod ptt,
        CatProtocol cat,
        bool rigConnected)
    {
        var call = (callsign ?? string.Empty).Trim().ToUpperInvariant();
        if (call.Length == 0)
            return TransmitReadiness.Blocked("Set your callsign in Setup before transmitting.");
        if (call.Length < 3 || !call.Any(char.IsLetter) || !call.Any(char.IsDigit))
            return TransmitReadiness.Blocked("The callsign in Setup does not look like an amateur callsign.");

        if (!hasModem)
            return TransmitReadiness.Blocked("This mode has no modem in this build, so nothing can be sent.");
        if (!payloadPresent)
            return TransmitReadiness.Blocked("There is nothing to transmit.");

        if (ptt == PttMethod.Gpio)
            return TransmitReadiness.Blocked("GPIO PTT is not available on this Windows build.");

        if (cat == CatProtocol.Icom)
            return TransmitReadiness.Blocked(
                "Icom CI-V is not implemented. Use rigctld/Hamlib with CAT PTT, or Simulated CAT with RTS/DTR for PTT-only keying.");

        if ((ptt is PttMethod.Rts or PttMethod.Dtr) && cat == CatProtocol.Rigctld)
            return TransmitReadiness.Blocked(
                "RTS/DTR PTT needs a serial CAT selection; rigctld provides CAT PTT over TCP.");

        if (!rigConnected && (ptt is PttMethod.Cat or PttMethod.Rts or PttMethod.Dtr))
            return TransmitReadiness.Blocked($"Connect the rig link before transmitting with {ptt.ToString().ToUpperInvariant()} PTT.");

        return TransmitReadiness.Allowed;
    }
}
