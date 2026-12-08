# Architecture

This document explains how Baudwork is put together and why the parts are
separated the way they are. It describes the desktop app in `native/`; the
browser reference implementation in `src/` mirrors the same engine closely
enough to serve as a parity check.

## Layers

```
┌──────────────────────────────────────────────────────────────┐
│ Baudwork.App   (net8.0-windows)                              │
│   Views/        Avalonia pages: Home, Modes, Operate, Log,   │
│                 DX, Rig, Tools, Diagnostics, Setup           │
│   Services/     WorkbenchViewModel, AudioEngine (WASAPI),     │
│                 StateStore, DxClusterClient, Diagnostics     │
├──────────────────────────────────────────────────────────────┤
│ Baudwork.Core   (net8.0, platform-neutral)                   │
│   Data/         ModeCatalog, BandPlan                        │
│   Dsp/          FFT, Resampler, capture health               │
│   Codecs/       shared character/code tables                 │
│   Modems/       CW, RTTY, PSK, Olivia, Hell, SSTV, FT8/FT4    │
│   Modes/        slot clock, transmit coordinator + safety    │
│   Radio/        CAT link, frequency maths                    │
│   Log/          QSO model, ADIF read/write                   │
├──────────────────────────────────────────────────────────────┤
│ libs/ft8.dll    native C bridge over third_party/ft8_lib     │
└──────────────────────────────────────────────────────────────┘
```

The rule that keeps this testable: **core never references Windows, NAudio or
Avalonia.** Everything that needs a device is an interface the app implements and
the tests fake. That is why the transmit ordering, slot scheduling and PTT
release can be proven by the test suite on a machine with no radio.

## Data flow of a transmission

1. The operator chooses a mode and text. `WorkbenchViewModel` asks the mode's
   `IMode` implementation to encode audio at the 12 kHz modem rate.
2. `TransmitSafety` checks the preconditions: callsign set, mode has a real
   modem, PTT method chosen, audio output available. If any fail, the button is
   disabled and the reason is shown instead.
3. `TransmitCoordinator` places the start on a UTC slot boundary for slot-based
   modes (FT8/FT4) and computes a PTT lead (default 300 ms).
4. The coordinator sequences **PTT assert → audio start → audio end → PTT
   release**, reporting each step. A failure aborts before the following step.
5. The audio engine resamples to/from the card rate (typically 48 kHz). Capture
   continuity is tracked as a gap count so a stalled device is visible.
6. On Escape, cancel or shutdown the transmission is stopped and the line
   released; a failed release gets one retry and is surfaced as its own result.

## The mode catalogue

`ModeCatalog` holds every mode, with real timing, bandwidth, offset and ADIF
metadata. A mode "has a modem" when its `NativeId` resolves in `ModeRegistry`;
`ModeTotals` counts those. Modes without a working modem remain catalogued and
browsable so operators can see the full digital-mode landscape, but their
transmit is disabled rather than sending a placeholder waveform. This is the
single most important honesty rule in the design.

FT8 and FT4 are special: the modulator/demodulator lives in the vendored
`ft8_lib` C library, reached through `libs/ft8.dll` (`native/ft8_wrapper.c`). The
app probes the DLL at startup. If it cannot load, the modes stay catalogue-only;
the `Baudwork.Core.NoNativeProbe` test project runs a child process with the DLL
absent to keep that promise honest.

## Web reference implementation

`src/` is a React + TypeScript workbench reusing the same mode tables and modem
algorithms. Its value is the **round-trip check** (`bun run roundtrip`): every
mode encodes text to audio and decodes it back in a browser-friendly language,
giving an independent oracle for the C# ports. When the two disagree after a
small-number rounding boundary, the JavaScript behaviour wins (hence
`Dsp.Dsp.Round`).

The browser app is **not** the shipping product and is currently mid-refactor;
see the known gaps in [CONTRIBUTING.md](../CONTRIBUTING.md#known-gaps).

## State

One JSON file, `%LOCALAPPDATA%\Baudwork\state.json`, written atomically with a
short debounce and a one-generation `state.json.bak`. It holds audio and rig
settings, preferences, bookmarks, macros and the QSO log. If the primary file is
corrupt the backup is loaded and a note is shown; a missing file starts fresh
without a warning. On first run after the rename, an existing
`%LOCALAPPDATA%\Aether` folder is copied in once — never overwriting a folder
that already exists.

## Diagnostics

`Services/Diagnostics.cs` builds a read-only report: build, station, rig/PTT and
audio settings in force, and a fill-in on-air checklist. It opens no device, port
or socket, and never reads the log. The page's **Export bench report** button is
the only way it leaves the process, and only when clicked.
