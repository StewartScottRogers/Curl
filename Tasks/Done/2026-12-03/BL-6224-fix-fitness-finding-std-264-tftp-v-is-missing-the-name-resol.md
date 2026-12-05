---
id: BL-6224
title: Fix fitness finding STD-264: TFTP -v is missing the name-resolution lines for the target host
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/UdpDatagramConnector.cs, Curl.Original.Protocol.Tftp.UnitLibrary/TftpTransferEvents.cs, Curl.Original.Protocol.Tftp.UnitTests/TftpResolveVerboseLinesTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-03
---
# BL-6224 — Fix fitness finding STD-264: TFTP -v is missing the name-resolution lines for the target host

## Goal

STD-264 from the outside fitness review of 2026-12-02T1448 no longer reproduces: TFTP -v is missing the name-resolution lines for the target host. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 3 runs, Linux 1) · **Area:** TFTP verbose output, both platforms. The SOCKS-proxy part of this (BL-6136) is fixed.
- **Server:** any TFTP server on `127.0.0.1:45069` serving `hello.txt`.
- **Repro:**
  - `curl -sS -v -o /dev/null tftp://localhost:45069/hello.txt`
  - `curl -sS -v -o /dev/null --resolve localhost:45069:127.0.0.1 tftp://localhost:45069/hello.txt`
- **Expected (REF1 8.22 and REF2 8.18):** the first prints `* Host localhost:45069 was resolved.`, `* IPv6: ::1`, `* IPv4: 127.0.0.1` before `* Trying [::1]:45069...`. The second prints `* [DNS] added localhost:45069:127.0.0.1 to cache`, `* Hostname localhost was found in DNS cache`, `* Host localhost:45069 was resolved.`, `* IPv6: (none)`, `* IPv4: 127.0.0.1`.
- **Actual (.NET):** the first starts with `* Trying [::1]:45069...`; the second prints only `* [DNS] added …` and then `* Trying 127.0.0.1:45069...`. The port prints these lines for dict, gopher and ftp.
- **Likely location:** `Curl.Networking.UnitLibrary/UdpDatagramConnector.cs` (~line 152) sends `_log.Resolved(...)` only to the diagnostic log, not to the transfer events; alternatively `Curl.Original.Protocol.Tftp.UnitLibrary/TftpTransferEvents.cs` (which writes `Trying`) should emit them.
- **Acceptance check:** both repros print the same resolve and DNS-cache lines as REF, in the same order, before `Trying`.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] both repros print the same resolve and DNS-cache lines as REF, in the same order, before `Trying`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Original.Protocol.Tftp.UnitTests/TftpResolveVerboseLinesTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Measured with curl 8.23.0 (reference Git for Windows build, a Debug libcurl) against a closed loopback UDP port: `tftp://localhost:45069/hello.txt` prints `Host localhost:45069 was resolved.`, `IPv6: ::1`, `IPv4: 127.0.0.1` then `Trying [::1]:45069...`; with `--resolve localhost:45069:127.0.0.1` it prints `[DNS] added ...`, `Hostname localhost was found in DNS cache`, `Host localhost:45069 was resolved.`, `IPv6: (none)`, `IPv4: 127.0.0.1`, then `Trying 127.0.0.1:45069...`. The built Curl.Console prints exactly these lines in that order for both repros; an IP address literal prints none, as curl does.
- Cause: `UdpDatagramConnector` only logged the resolve to the diagnostic log. Fix: new `DatagramResolution` record and `DatagramOpenResult.Resolution`/`WithResolution`/`WithChannel` (Curl.Protocol.Abstractions); the connector attaches it to its opened and exit 7 results; `TftpTransferEvents.Resolved` reports the lines before `Trying`, and the handler calls it on success and on a connect failure; `EndPointRecordingDatagramConnector` now keeps the resolution when it wraps the channel (it dropped it).
- Not matched: a `--resolve` wildcard entry (`*:port`) names the real host, where curl's cache entry names `*`; and `-4`/`-6` filtering of the IPv6/IPv4 lines is not separately measured.
- Tests: `TftpResolveVerboseLinesTests` (5), `UdpDatagramConnectorResolutionTests` (5), `DatagramOpenResultTests` (+3), `EndPointRecordingDatagramConnectorTests` (+1). Fast tests green: Tftp 323, Networking 5229, Protocol.Abstractions 1698, Engine 3409, Console 3598, Conformance 4472. `dotnet build Curl.slnx -warnaserror` clean.
- Quality: `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Tftp.UnitLibrary,Curl.Networking.UnitLibrary,Curl.Protocol.Abstractions.UnitLibrary,Curl.Engine.UnitLibrary` reports 0 failing members.
- Touches widened beyond the finding's list: Curl.Protocol.Abstractions.UnitLibrary/DatagramOpenResult.cs and DatagramResolution.cs, Curl.Original.Protocol.Tftp.UnitLibrary/TftpProtocolHandler.cs, Curl.Engine.UnitLibrary/EndPointRecordingDatagramConnector.cs and their tests.
## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 10bdb17a 36a0d677 06ae493a efc6e1b7.
- 2026-12-03: Doing -> Done. Fixed: TFTP -v prints the name-resolution lines as curl 8.23.0; quality 0 failing
