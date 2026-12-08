# Contributing to Baudwork

Thanks for helping. This is an amateur-radio tool, so correctness has a safety
dimension: a mistake in the transmit path can hold a transmitter keyed. Please
read the invariants below before touching anything under `Modes/` or `Radio/`.

## Prerequisites

| Component | Requirement | Used for |
| --- | --- | --- |
| .NET SDK | 8.0 | desktop app and all tests |
| Bun (or Node 20+) | current | reference implementation, `roundtrip` |
| Visual Studio 2019 Build Tools | with x64 C++ workload | rebuilding `libs/ft8.dll` only |
| Windows SDK | for `makeappx.exe` / `signtool.exe` | MSIX packaging only |

Windows is required for the desktop app (it targets `net8.0-windows`), the CAT
serial link and MSIX packaging. The Core library and the browser app build
anywhere.

## Get running

```bash
cd native
dotnet build                                   # everything
dotnet test                                    # 142 tests (126 core + 16 app)
dotnet run --project src/Baudwork.App```

The FT8/FT4 decoder is a prebuilt `libs/ft8.dll`. The app copies it beside the
EXE and FT8 is available; without it the app still runs and FT8/FT4 are disabled
in the UI. To rebuild it after editing `native/native/ft8_wrapper.c` or the
vendored sources:

```bat
native\native\build-ft8.bat
```

## What to run before opening a pull request

Run the checks that cover your change, and say in the description which ones you
ran:

```bash
cd native && dotnet test Baudwork.sln -c Release   # required for any C# change
dotnet run --project src/Baudwork.App -- --screenshot out.png --page operate  # UI change
bun run roundtrip                                  # if you touched the web modem engine
bun run check                                      # if you touched files under src/
```

`--page` accepts `home`, `modes`, `operate`, `log`, `dx`, `rig`, `tools`,
`diagnostics` and `setup`. The screenshot mode needs no display and is the
quickest way to check layout without a radio attached.

## Transmit-safety invariants

These are enforced by tests. If you change the ordering, update the tests
deliberately, not incidentally.

1. **PTT before audio, audio before PTT release.** The rig is keyed before the
   waveform starts and unkeyed only after it ends.
2. **Nothing transmits without a ready path.** Callsign, a mode with a real
   modem, a selected PTT method and usable audio are all required; the UI
   explains which one is missing.
3. **Every failure aborts before the next step.** A failed PTT assert or a failed
   audio prepare must not start playback.
4. **Escape is a panic stop.** It cancels an active transmission or PTT test and
   releases the line; it must never leave the rig keyed.
5. **Shutdown drains before closing.** The workbench cancels in-flight work and
   waits for the PTT release before closing CAT and audio links.
6. **Unsigned or unavailable modems stay catalogue-only.** Do not add a
   placeholder waveform to make a mode "work". Set `NativeId` to null instead.
7. **No implicit connections.** A serial port, socket or telnet feed is opened
   only in response to an explicit operator action.

## Code conventions

- C# 12, nullable enabled, one type per file where practical.
- Core (`Baudwork.Core`) is platform-neutral and must not reference Windows
  APIs, NAudio or Avalonia. UI and device code live in `Baudwork.App`.
- Rounding that affects symbols or pixels goes through `Dsp.Dsp.Round`, which
  mimics JavaScript's round-half-up instead of `Math.Round`'s banker's rounding.
  This keeps the native and web decoders in parity.
- Tests are xUnit, named `SubjectCondition_Expectation`.
- Keep comments about *why*; the code says what.

## Adding a mode

Catalogue entries live in `native/src/Baudwork.Core/Data/ModeCatalog.cs`. A mode
needs real timing, bandwidth and ADIF metadata. To make it transmit, register a
modem in `ModeRegistry` implementing the `IMode` interface, then set `NativeId`
so `ModeCatalog.Totals` counts it as native. Add encode/decode coverage to
`tests/Baudwork.Core.Tests/RoundTripTests.cs`.

## Known gaps

- The browser app under `src/` is mid-refactor: `App.tsx` was repaired, but
  `src/pages/Rig.tsx` still references an undefined `audio`/`setAudio`, so
  `bun run build` and `bun run check` fail there. The desktop app is unaffected.
- `src/components/Topbar.tsx` and `MainContent.tsx` are placeholder stubs; the
  real UI lives in `App.tsx`.
- No on-air or hardware testing has been done in CI. PTT timing, ALC behaviour
  and real rig compatibility are unverified.

## Commit and PR conventions

- Keep a commit to one logical change; describe *why* in the subject.
- Note in the PR which checks you ran and on what OS/rig.
- Security issues: do not open a public PR or issue — see [SECURITY.md](SECURITY.md).
