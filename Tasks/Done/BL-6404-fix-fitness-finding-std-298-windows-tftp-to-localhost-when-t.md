---
id: BL-6404
title: Fix fitness finding STD-298: Windows TFTP to `localhost` when the server listens only on IPv4: the port falls back to 127.0.0.1 and succeeds while `-v` reports a connection to ::1; curl fails with exit 7
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/UdpDatagramConnector.cs, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpDownload.cs, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitTests/TftpIcmpUnreachableAddressFallbackTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6404 — Fix fitness finding STD-298: Windows TFTP to `localhost` when the server listens only on IPv4: the port falls back to 127.0.0.1 and succeeds while `-v` reports a connection to ::1; curl fails with exit 7

## Goal

STD-298 from the outside fitness review of 2026-12-04T2128 no longer reproduces: Windows TFTP to `localhost` when the server listens only on IPv4: the port falls back to 127.0.0.1 and succeeds while `-v` reports a connection to ::1; curl fails with exit 7. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-298`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows, 2+ runs) · **Area:** TFTP address fallback
- **Note:** the previous report recorded this as a deliberate port design (`PortUnreachableReportingDatagramChannel`) and did not file it. It is filed now because the port's `-v` output also misreports which address was used, and the port's target behaviour (curl 8.23.0) is exit 7.
- **Server:** any TFTP server bound only to `127.0.0.1:39607` serving `hello.txt` (a Python mock using `socket.bind(('127.0.0.1',39607))` is enough).
- **Repro:** `curl -sS tftp://localhost:39607/hello.txt -w "[%{size_download}|%{remote_ip}|%{exitcode}]\n"`, and the same with `-v -o /dev/null`.
- **Expected (REF1 8.23.0 and Git curl 8.22.0):** `curl: (7) Received too short packet`, `[0|::1|7]`; with `-v`: `Trying [::1]:39607...`, `Established connection to localhost (::1 port 39607)`, then repeated `* Received too short packet` (ICMP port unreachable), then failure.
- **Actual (.NET Windows):** prints `hello tftp`, `[11|127.0.0.1|0]`, exit 0; `-v` still says `Trying [::1]:39607...` and `Established connection to localhost (::1 port 39607)`, then OACK and data lines, with no line about moving to IPv4.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/UdpDatagramConnector.cs` (per-address connect loop, around line 275) with `Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpDownload.cs` ("too short packet" handling): an ICMP unreachable on the first address is treated as a reason to try the next address.
- **Acceptance check:** the repro prints `curl: (7) Received too short packet` and `[0|::1|7]`, and `-v` shows the repeated `Received too short packet` lines and nothing from 127.0.0.1 — or, if the fallback stays by design, `-v` names 127.0.0.1 as the address used and an ADR records the difference.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro prints `curl: (7) Received too short packet` and `[0|::1|7]`, and `-v` shows the repeated `Received too short packet` lines and nothing from 127.0.0.1 — or, if the fallback stays by design, `-v` names 127.0.0.1 as the address used and an ADR records the difference. Either a fix or an ADR recording the difference ("Decided by Claude under Stewart's delegation") satisfies this finding, as its acceptance check says.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitTests/TftpIcmpUnreachableAddressFallbackTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured Windows curl 8.23.0: a closed TFTP UDP port, `localhost` or `127.0.0.1`, ends `curl: (7) Received too short packet`, `[0|::1|7]`, no fallback. The EXT-100 fallback to the next address is kept for Linux and macOS and turned off on Windows: `UdpDatagramConnector.MovesToNextAddressAfterRefusal` (default `!OperatingSystem.IsWindows()`, like `FiltersAddressLiterals`) is passed to `PortUnreachableReportingDatagramChannel`. The TFTP handler already answers the refusal as `Received too short packet`. Tests: Networking channel and connector tests for both settings; `TftpIcmpUnreachableAddressFallbackTests` pins exit 7, the message and `-v` naming only ::1.

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 2a135ec3 f41dddef 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. TFTP no longer falls back to the next address after an ICMP unreachable on Windows, as curl 8.23.0: exit 7 Received too short packet
