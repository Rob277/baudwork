# Baudwork — native HF digital workbench

A native Avalonia desktop app for HF digital modes, ported from the TypeScript
reference implementation in this repository. The modem engine, catalogue and
band plan are shared with the web app; the TypeScript round-trip tests are the
parity oracle. Baudwork is released under the MIT License; see the repository
`LICENSE`.

## Projects

| Path | Purpose |
| --- | --- |
| `src/Baudwork.Core` | `net8.0` library: catalogue, DSP, character codecs, modems, frequency/band plan, ADIF, CAT |
| `src/Baudwork.App` | `net8.0-windows` Avalonia app: workbench UI, WASAPI audio, persisted state |
| `tests/Baudwork.Core.Tests` | xUnit suite, including the ported round-trip cases and service tests |

The repository has the .NET 8 SDK, so the projects target `net8.0`. Retargeting
to a newer SDK is a one-line change in each csproj; the core has no Windows-only
APIs.

## Run the app

```bash
cd native
dotnet run --project src/Baudwork.App
```

The state file lives at `%LOCALAPPDATA%\Baudwork\state.json` and is written with a
short debounce. No account is needed and nothing leaves the machine.

A window can be rendered to a PNG for a layout check without a display:

```bash
dotnet run --project src/Baudwork.App -- --screenshot "$PWD/home.png" --page home
```

`--page` accepts `home`, `modes`, `operate`, `log`, `dx`, `rig`, `tools`,
`diagnostics` or `setup`.

`--selftest` raises real click events on every navigation entry, rebuilds every
page twice, and writes timings plus any exception to `baudwork-selftest.log`
beside the executable. It is the quickest way to check that no page throws when
it is rebuilt, which is what `ResetAsync` and a mode change do.

## What the app includes

- **Dashboard** — current dial, station status, recent contacts, bookmarks and
  honest build limits.
- **Mode catalogue** — all 75 entries, family chips and search. Selecting a mode
  opens Operate with its real bandwidth, offset and ADIF mapping.
- **Operate** — a conventional waterfall (frequency left to right, time
  scrolling down) with pause/resume, left/right pan, centre, a 5–120 s history
  selector and frequency zoom, per-mode controls, a bounded decode list with
  Reply and Log actions, typed transmit or SSTV frame picking, VFO dial/centre
  maths, bookmarks and audio settings. Transmit is blocked until the callsign,
  mode and PTT path are ready; the reason is shown under the mode title.
  **Escape** is a panic stop for an active transmission or PTT test.
- **Log** — contact entry, filters, ADIF import/export, delete, persisted locally.
- **DX** — explicit live DX Spider/AR-Cluster telnet feed with login, reconnect
  and status, plus the local spot store, per-band map and propagation reference.
  Nothing connects until **Connect** is pressed.
- **Rig** — serial CAT for Kenwood/Yaesu, rigctld over TCP, simulated CAT,
  RTS/DTR/CAT/None PTT, configurable PTT lead, frequency send/readback and a
  two-second PTT test that can be stopped immediately.
- **Tools** — macros, CW sidetone keyer, CW reader over the receive buffer,
  signal generator and an FFT analyser.
- **Diagnostics** — bench readiness for an on-air session: whether the FT8
  bridge and every compiled modem loaded, the audio device count, the rig link
  and capture state, and an **Export bench report** button that writes a
  Markdown file describing the build, station, rig/PTT and audio settings in
  force, with a fill-in checklist for the test. It opens no device, port or
  socket and never includes the log.
- **Setup** — callsign/grid, default mode and band, VFO readout, transmit
  confirmation and data reset. The state file keeps the last typed message and
  a one-generation `state.json.bak` for recovery.

### Modes with working modems

CW, RTTY 45/75/wide, PSK31 through PSK1000, Olivia 4/125 through 32/1000, Feld
Hell 80/122/245, FT8, FT4 and the ten SSTV modes. FT8 and FT4 use the vendored
MIT-licensed `kgoba/ft8_lib` C decoder through `libs/ft8.dll`; the app aligns
decodes and transmit starts to UTC slots, keys PTT 300 ms before the boundary,
and returns time/frequency/SNR lines. Audio/output and PTT failures abort before
the next step, and a watchdog stops playback that outlives its expected
duration.
If `ft8.dll` cannot be loaded, FT8 and FT4 remain catalogued but are disabled
instead of claiming a working modem. JS8Call, JT65, MT63,
VARA and the other weak-signal entries are catalogued with real timing,
bandwidth and ADIF metadata, but transmit is disabled rather than sending a
placeholder waveform.

The native FT8 bridge is built from `native/native/ft8_wrapper.c` and
`third_party/ft8_lib` (MIT). `libs/ft8.dll` is copied beside the app and the
Core test output. To rebuild it with Visual Studio 2019 Build Tools:

```bat
native\native\build-ft8.bat
```

### Audio and CAT limits

Audio is WASAPI through NAudio. Output tries exclusive mode first and falls back
to shared. Tools playback can be simulated, but an actual transmission requires
a usable output and aborts before PTT if audio cannot be prepared. The audio
engine resamples capture to the 12 kHz modem rate. The PTT lead defaults to
300 ms and can be changed in Rig control for interfaces that key slowly. A
failed PTT release is reported as its own transmit result, and an aborted
transmission gets one automatic PTT-release retry. On shutdown, the workbench cancels the
active transmission and waits for its PTT release before closing the CAT and
audio links. No hardware was available to exercise this path in the build
environment. Capture continuity is tracked as a gap count in the audio panel
so a stalled input is visible before it is mistaken for poor propagation.

### Bench qualification

This build is labelled an alpha (0.5.0) until an on-air session has been run.
The automated tests cover the state machine and the modem audio round trip, not
real electrical PTT timing. Before treating a station as ready, run this short
bench check with a dummy load and the lowest usable power:

1. Set the callsign in Setup and connect the simulated rig; confirm the transmit
   button remains disabled until the PTT path is ready.
2. Connect the real CAT/PTT path. Use **Test PTT (2 s)** and verify the rig keys
   and unkeys, then press **Stop PTT test** or Escape while it is active.
3. Start a short FT8/FT4 transmission at low power and confirm PTT asserts
   before audio, audio starts on the UTC boundary, and PTT releases afterwards.
4. Repeat while closing the window and while pressing Escape. The CAT link must
   remain open until the release attempt completes.
5. Record the radio interface, audio device, PTT method, measured lead and
   release latency, and any ALC movement. A release that stays keyed is a stop
   condition, not a UI bug.

CAT uses `System.IO.Ports` for serial CAT and RTS/DTR, and a TCP client for
rigctld. Icom CI-V is not implemented directly: use rigctld/Hamlib with CAT PTT
for Icom control, or Simulated CAT with RTS/DTR for PTT-only serial keying.
Selecting Icom CI-V itself is refused rather than sending binary frames the app
does not understand. rigctld readback has a bounded timeout and closes the link
if the server stops answering. GPIO is shown but unavailable on this Windows
build. No serial port is opened until Connect is pressed.

## Tests

```bash
cd native
dotnet test
```

The suite covers the catalogue totals, parity round trips for text and picture
modems, FT8/FT4 encode-and-decode through the native bridge, UTC slot
scheduling, transmit PTT/audio ordering, PTT-release failures and the
failed-transmission release retry, watchdog aborts, transmit-readiness guards,
capture-gap detection, logging duplicate protection, state backup recovery,
shutdown waiting for an active PTT operation, a child-process regression that
runs without `ft8.dll` and verifies
the modes stay catalogue-only with transmit disabled, DX spot parsing,
frequency parsing and dial/centre conversion, band-plan calling frequencies,
ADIF read/write including malformed input, FFT, CAT sentence parsing and
rigctld frequency readback, and the resampler.

## Publish and package

A self-contained single-file Windows build:

```bash
cd native
dotnet publish src/Baudwork.App -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -o publish
```

The output is `publish/Baudwork.exe`; with `IncludeNativeLibrariesForSelfExtract`
the FT8 bridge is bundled and extracted on first use. Without single-file
publishing, keep `ft8.dll` beside the EXE.

For a versioned portable release, run the packaging script from `native`:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/package-release.ps1
```

It runs the Release tests, publishes to a clean staging directory, removes
debug symbols, includes the README, project license and third-party notices,
and writes:

- `artifacts/Baudwork-<version>-win-x64.zip`
- `artifacts/SHA256SUMS.txt`

If `-CertificatePath` or `-CertificateThumbprint` is supplied, the portable
`Baudwork.exe` is signed before it is placed in the ZIP.

The version comes from `Baudwork.App.csproj`; override it with `-Version 1.2.3`.
Use `-SkipTests` only when the tests have already been run for the exact
revision being packaged. The ZIP is the portable build; the MSIX package below
is the installer.

### MSIX installer

The Windows SDK's `makeappx.exe` and `signtool.exe` can build and sign an
x64 MSIX package from the same publish output:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/package-msix.ps1 `
  -CertificatePath .\codesign.pfx
```

The package targets Windows 10 1809 or later. It is written to
`artifacts/Baudwork-<version>-x64.msix` with a `.sha256` file. The installer
icons are generated by `scripts/make-installer-assets.ps1` and live in
`installer/Assets`.

For a certificate in the current user's certificate store, pass its
thumbprint instead of a PFX:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/package-msix.ps1 `
  -CertificateThumbprint <thumbprint>
```

The manifest publisher is read from the signing certificate subject, because
Windows requires the two to match exactly. Passing `-Publisher` is optional and
is rejected when it differs from the certificate subject. For a PFX password,
set `BAUDWORK_SIGNING_PFX_PASSWORD` in the environment; the script reads it
without putting it in the README or PowerShell command line.
The signing script timestamps with DigiCert by default; pass `-TimestampUrl`
to use another RFC 3161 timestamp service.

Without a certificate the script warns, leaves the package unsigned, and uses
the placeholder publisher `CN=Baudwork`. An unsigned MSIX is useful for checking
the package layout, but Windows will not install it on a normal machine and it
is not a public release. Public
distribution requires an Authenticode code-signing certificate from a trusted
certificate authority; a self-signed certificate is for local testing only.
`scripts/sign-release.ps1` can also sign an already-built `Baudwork.exe` or
`.msix` directly.

## Parity notes

Parity means decoded copy matches after upper-case/trim, and picture error is
under the threshold, not that every float is bit-identical. `Dsp.Dsp.Round`
exists because JavaScript rounds halves up while `Math.Round` rounds to even,
which shifts symbol and pixel boundaries.
