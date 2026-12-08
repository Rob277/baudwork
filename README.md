# Baudwork — HF digital workbench

Baudwork is a free, local-first workbench for the HF digital modes: CW, RTTY,
PSK, Olivia, Feld Hell, FT8/FT4 and SSTV. It runs as a **native Windows desktop
app** (Avalonia / .NET 8) that is the shipping product, alongside a browser
reference implementation that shares the same modem engine and is used as the
parity oracle during development.

- **No account, no cloud, no telemetry.** Audio stays on the machine. The only
  network feature is an explicit, operator-initiated DX cluster connection.
- **Real modems only.** Every mode either ships a working modulator/demodulator
  or is catalogued with transmit disabled. Nothing sends a placeholder waveform.
- **MIT licensed.** Copyright (c) 2026 Baudwork contributors.

> **Status: alpha 0.5.0.** The automated suite is green, but the transmit path
> has not yet been exercised on real radio hardware. Treat it as bench-only
> until you have completed the [bench checklist](native/README.md#bench-qualification)
> with a dummy load.

## Repository layout

| Path | What it is |
| --- | --- |
| `native/` | **The desktop app.** Avalonia UI, DSP, modems, CAT, audio, packaging. Start here. |
| `src/` | Browser reference implementation (React + TypeScript) of the same modes. |
| `scripts/` | Web helper scripts (`roundtrip.ts`). |
| `native/scripts/` | PowerShell build, packaging and signing scripts. |
| `native/third_party/ft8_lib/` | Vendored `kgoba/ft8_lib` C decoder (MIT). |
| `native/installer/` | MSIX manifest template and generated tile assets. |

## Quick start

**Desktop app** (Windows, .NET 8 SDK):

```bash
cd native
dotnet build
dotnet test
dotnet run --project src/Baudwork.App
```

Settings and log are stored in `%LOCALAPPDATA%\Baudwork\state.json`.

**Reference implementation** (any OS, Bun/Node):

```bash
bun install
bun run dev        # Vite dev server on 127.0.0.1
bun run roundtrip  # modem encode/decode parity check
```

Note: `bun run build` currently fails on `src/pages/Rig.tsx` — the browser app is
mid-refactor. See [CONTRIBUTING.md](CONTRIBUTING.md#known-gaps).

## Build the release

Portable ZIP and MSIX installer are produced with the scripts in `native/scripts`:

```powershell
cd native
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/package-release.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/package-msix.ps1 -CertificatePath .\codesign.pfx
```

Output lands in `native/artifacts/` (ignored by git — rebuild rather than commit).

## Documentation

- [native/README.md](native/README.md) — desktop app: features, modems, audio and
  CAT limits, bench qualification, testing, publishing and MSIX signing.
- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) — how the engine, app and native
  bridge fit together, and why the safety rules are where they are.
- [CONTRIBUTING.md](CONTRIBUTING.md) — building, testing, code conventions, the
  transmit-safety invariants, and known gaps.
- [SECURITY.md](SECURITY.md) — reporting a vulnerability, and what the app does
  and does not do with your data.
- [CHANGELOG.md](CHANGELOG.md) — release history.
- [THIRD-PARTY-NOTICES.md](native/THIRD-PARTY-NOTICES.txt) — bundled licences.
