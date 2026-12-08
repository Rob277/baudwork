# Security

## Reporting a vulnerability

Please report security issues privately, not in a public issue. Use GitHub's
**Report a vulnerability** (private security advisory) on this repository. If that
is unavailable, contact the maintainers through the address listed on the
repository profile.

Please include the version (`Setup` → About shows it, or `Diagnostics`), your
Windows version, and steps to reproduce. We aim to acknowledge within a week.

## Scope and threat model

Baudwork is a **local-only** desktop application. It has no server, no accounts,
no telemetry and no auto-update.

| Data | Where it goes |
| --- | --- |
| Settings and the QSO log | `%LOCALAPPDATA%\Baudwork\state.json` on this machine only |
| Received audio | processed in memory; never written unless you export it |
| DX cluster | a telnet connection to the callsign/host **you** enter, only after **Connect** |
| Rig control | a serial port or rigctld socket **you** configure, only after **Connect** |

The diagnostics report is written only when you click **Export bench report**. It
contains build, station, rig/PTT and audio settings plus a fill-in checklist; it
does **not** contain your log, macros or passwords. Review it before sharing.

## Practical risks worth knowing

- **You choose the rig and power.** The app cannot protect an antenna or a final
  from a mis-set rig. Use a dummy load and the lowest usable power for the first
  test, and see the bench checklist in `native/README.md`.
- **Keys are only as safe as the file system.** There are no keys or secrets in
  the app itself; only your local state file, which any process running as your
  user can read. Protect your Windows account accordingly.
- **Only run signed builds from a source you trust.** Release binaries are
  distributed with a SHA-256 checksum (`SHA256SUMS.txt`); verify it. Releases
  built with a code-signing certificate are Authenticode-signed — check the
  signature before installing the MSIX on a machine that matters.
- **The DX feed is plain telnet.** Usernames/passwords for DX clusters are sent
  over an unencrypted connection, which is how the clusters operate; do not reuse
  a password that matters elsewhere.
