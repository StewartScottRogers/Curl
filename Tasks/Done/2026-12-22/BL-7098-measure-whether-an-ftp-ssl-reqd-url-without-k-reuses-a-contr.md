---
id: BL-7098
title: Measure whether an ftp:// --ssl-reqd URL without -k reuses a control connection opened with -k
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/OptionGroupConnectionSettings.cs, Transfer/Engine/Curl.Engine.UnitTests/OptionGroupConnectionSettingsFtpTests.cs, Hosts/Curl/Curl.Console.UnitTests/ReusedStartTlsCertificateCheckTests.cs, Hosts/Curl/Curl.Console/Internals.md]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7098 — Measure whether an ftp:// --ssl-reqd URL without -k reuses a control connection opened with -k

## Goal

An `ftp://` URL that asks for TLS and a verified certificate never runs on a control connection an earlier `--next` group secured with `-k`, unless curl itself does so.

## Context

Found while working on BL-7062, by reading only; neither Curl nor curl was measured. `OptionGroupConnectionSettings.ComparedFor` leaves the TLS options out of the pool comparison when the target is not opened with TLS, and an `ftp://` target under `--ssl-reqd` is not. FTP keeps the control connection `AUTH` secured (ADR-0861), and `FtpKeptConnection.LoginKeyOf` holds the TLS level but not the TLS options. So `-k --ssl-reqd ftp://h/a --next --ssl-reqd ftp://h/b` may send the second transfer over an unverified connection; the same goes for `--cacert` and `--pinnedpubkey`.

## Acceptance criteria

- [x] Notes record what curl does for `-k --ssl-reqd ftp://h/a --next --ssl-reqd ftp://h/b` against a self-signed server, measured with `Record-CurlExchange.ps1`.
- [x] A test through the production composition pins Curl's answer. If curl reuses the unverified connection, an ADR states whether Curl does, and why.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured with `Record-CurlExchange.ps1 -Ftp`, `-k --ssl-reqd ftp://h/a --next --ssl-reqd ftp://h/b` against its self-signed server:

- curl 8.24.0 (official Windows build, LibreSSL) and 8.23.0 (Windows, Schannel): the second group did not take the kept control
  connection; it opened a new one. The recorder serves one session, so that connection ended on `-m` (exit 28) before any
  certificate was judged. With `-k` in both groups the connection was reused (one `AUTH`, two `RETR`, exit 0).
- Both also opened a new connection when the second group differed only by `--cacert` or `--pinnedpubkey` (`-k` in both), and with
  `--ftp-ssl-control` or `--ssl` in place of `--ssl-reqd`; 8.23.0 also for `--tls-max 1.2` (not run on 8.24.0). Without any of the
  three, `ftp://` was reused though `-k` differed. 8.22.0 (Git for Windows) agreed in every case it was run on: all but
  `--tls-max` and the reuse with `-k` in both groups.
- curl 8.18.0 did reuse the unverified connection, and sent the second transfer's commands over it.

Curl did reuse it: the new tests failed on the code before the fix with a second `RETR` on the unverified connection (`--ssl-reqd`,
`--ssl`, `--ftp-ssl-control`, `--pinnedpubkey`, `--cacert`). With `--ftp-ssl-control` it exited 0, downloading the file from the unverified server.

Cause: `OptionGroupConnectionSettings.ComparedFor` left the TLS options out for every target not opened with TLS. It now
compares them for an `ftp://` target of a group that asks for TLS at any level. curl does the same, so no ADR.

Fixed in `dcdd73336b`. Fast tests on Windows: Curl.Engine 3606, Curl.Console 3871, Curl.Conformance 4710, Curl.Conformance.UnitProgram 343
passed, none failed. `Measure-CodeQuality.ps1 -Library Curl.Engine.UnitLibrary`: no failing member. The solution-wide box waits for CI.

SMTP, IMAP and POP3 are not affected: they never keep a connection `STARTTLS` secured (pinned by `ReusedStartTlsCertificateCheckTests`).
- 2026-12-22: CI run 51176245761 (0606877673): Build and test passed on Windows and Linux, and Quality gates (windows-latest) passed. macOS had not run yet.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: fe86f188 cac6216f efc6e1b7.
- 2026-12-22: Doing -> Done. Fixed and pushed; CI run 51176245761 (0606877673) passed the build, fast tests and quality gates on Windows and the build and fast tests on Linux.
