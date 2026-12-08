using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Baudwork.Core.Data;
using Baudwork.Core.Modes;
using Baudwork.Core.Radio;

namespace Baudwork.App.Services;

/// <summary>
/// Read-only environment snapshot for a bench-test report. Nothing here opens a
/// device, port or socket: it only reads what the user has configured so an
/// on-air session can be described accurately when something goes wrong.
/// </summary>
public static class Diagnostics
{
    public static string AppVersion =>
        (Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? "0").Split('+')[0];

    public static bool NativeFt8Loaded =>
        ModeRegistry.TryGet("ft8", out var modem) && modem is not null;

    public static string BuildReport(WorkbenchViewModel vm)
    {
        var state = vm.State;
        var io = new StringBuilder();
        io.AppendLine("# Baudwork bench-test report");
        io.AppendLine($"Generated: {DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm:ss}Z");
        io.AppendLine();

        io.AppendLine("## Environment");
        io.AppendLine($"App version: {AppVersion}");
        io.AppendLine($"OS: {RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})");
        io.AppendLine($"Runtime: {RuntimeInformation.FrameworkDescription}");
        io.AppendLine($"FT8 native bridge: {(NativeFt8Loaded ? "loaded" : "NOT loaded (FT8/FT4 disabled)")}");
        io.AppendLine($"Modems: {ModeCatalog.Totals.NativeTotal} of {ModeCatalog.Totals.Total} catalogue entries");
        io.AppendLine();

        io.AppendLine("## Station");
        io.AppendLine($"Callsign: {(string.IsNullOrWhiteSpace(state.Prefs.Callsign) ? "(not set)" : state.Prefs.Callsign)}");
        io.AppendLine($"Grid: {(string.IsNullOrWhiteSpace(state.Prefs.Grid) ? "(not set)" : state.Prefs.Grid)}");
        io.AppendLine($"Mode: {vm.Mode.Name} ({vm.Mode.Id}) · {vm.Mode.Bandwidth} Hz · offset {vm.Mode.OffsetHz} Hz");
        io.AppendLine($"Band / dial: {state.Band} · {Frequency.FormatHz(state.DialHz)} MHz");
        io.AppendLine($"Confirm transmit: {state.Prefs.ConfirmTransmit}");
        io.AppendLine();

        io.AppendLine("## Rig and PTT");
        io.AppendLine($"Rig: {(string.IsNullOrWhiteSpace(state.Rig.Name) ? "(unnamed)" : state.Rig.Name)}");
        io.AppendLine($"CAT: {state.Rig.Cat} · port {state.Rig.Port} @ {state.Rig.Baud} baud · " +
                      $"rigctld {state.Rig.TcpHost}:{state.Rig.TcpPort}");
        io.AppendLine($"PTT: {state.Rig.Ptt.ToString().ToUpperInvariant()} · lead {state.Rig.PttLeadMs} ms");
        io.AppendLine($"Link at export: {(vm.RigConnected ? "connected" : "closed")}");
        if (!string.IsNullOrWhiteSpace(vm.RigMessage))
            io.AppendLine($"Last rig message: {vm.RigMessage.ReplaceLineEndings(" ")}");
        io.AppendLine();

        io.AppendLine("## Audio");
        io.AppendLine($"Input: {DeviceLabel(state.Audio.InputDevice)}");
        io.AppendLine($"Output: {DeviceLabel(state.Audio.OutputDevice)}");
        io.AppendLine($"Rate {state.Audio.SampleRate} Hz · buffer {state.Audio.BufferSize} smp · " +
                      $"in {state.Audio.InputLevel}% · out {state.Audio.OutputLevel}% · drive {state.Audio.Drive}%");
        io.AppendLine($"Capture at export: {(vm.Listening ? $"open at {vm.HardwareRate} Hz" : "closed")} · " +
                      $"{vm.AudioHealth}");
        io.AppendLine($"Output path at export: {vm.AudioMode}");
        io.AppendLine();

        io.AppendLine("## Bench results");
        io.AppendLine("Fill these in while testing. A release that stays keyed is a stop condition.");
        io.AppendLine();
        io.AppendLine("- [ ] Test PTT (2 s) keys and unkeys the rig: yes / no");
        io.AppendLine("- [ ] Stop while keyed releases PTT: yes / no");
        io.AppendLine("- [ ] Measured PTT lead from command to RF: ______ ms");
        io.AppendLine("- [ ] Measured PTT release latency: ______ ms");
        io.AppendLine("- [ ] ALC during a normal transmission: none / some / heavy");
        io.AppendLine("- [ ] FT8 decodes heard on the waterfall: yes / no · count: ______");
        io.AppendLine("- [ ] Closing the window during a transmission left the rig keyed: yes / no");
        io.AppendLine("- [ ] Audio device(s) that worked: ____________________");
        io.AppendLine("- [ ] Fixed / notable frequency error reported by stations: ______ Hz");
        io.AppendLine();
        io.AppendLine("## Freeform notes");
        io.AppendLine();
        io.AppendLine("(rig model, interface, cable, antenna, anything that surprised you)");
        return io.ToString();
    }

    private static string DeviceLabel(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return "system default";
        var device = AudioEngine.Devices().FirstOrDefault(d => d.Id == id);
        return device?.Label ?? $"(configured, not present: {id})";
    }
}
