# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses
[Semantic Versioning](https://semver.org/). While the version is `0.x` an alpha,
minor releases may change behaviour.

## [Unreleased]

### Changed

- Project renamed from **Aether** to **Baudwork**. Existing settings in
  `%LOCALAPPDATA%\Aether` are copied once to `%LOCALAPPDATA%\Baudwork` on first
  start; the old folder is left untouched.
- ADIF exports now identify the program as `BAUDWORK`.

### Fixed

- Installer tile assets now render a "B" mark instead of the old letter.

### Documentation

- Added repository README, contributor guide, architecture, security notes and
  this changelog.

## [0.5.0] — 2026-12-08

### Added

- **Diagnostics** page: bench readiness (native FT8 bridge, compiled modems,
  audio device count, rig link, capture state) and an **Export bench report**
  button that writes a Markdown summary and a fill-in on-air checklist. The page
  opens no device, port or socket and never includes the log.
- Audio round-trip tests for CW, RTTY 45 and PSK31 across a 12 kHz ↔ 48 kHz
  resample, plus coverage for the bench report contents.

### Changed

- Version is now shown as `0.5.0 alpha` until an on-air session has been run.

## [0.1.0]

Initial native workbench: mode catalogue (66 entries, 31 with working native
modems), Operate with a conventional waterfall, QSO log with ADIF import/export,
DX cluster, serial/rigctld CAT with PTT methods, tools (macros, CW keyer and
reader, signal generator, FFT analyser), and a browser reference implementation
of the same modem engine.

