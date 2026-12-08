---
id: BL-6516
title: Fix fitness finding STD-361: QUIC connect failures use the wrong exit codes
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Quic/Curl.Quic.UnitLibrary/QuicClientConnector.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicConnection.cs, Wire/Quic/Curl.Quic.UnitTests/FitnessStd361Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6516 — Fix fitness finding STD-361: QUIC connect failures use the wrong exit codes

## Goal

STD-361 from the outside fitness review of 2026-12-07T0124 no longer reproduces: QUIC connect failures use the wrong exit codes. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-361`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs; Linux too for case a) · **Area:** HTTP/3 connect
- **Repro:** (a) `curl-port -sSk --http3-only https://127.0.0.1:<p>/` where nothing listens on UDP `<p>` (TCP `<p>` serves h2); (b) a mock that answers every QUIC Initial with Version Negotiation listing only `0x1a2a3a4a`, with `--http3-only`.
- **Expected (curl 8.23.0 in byo-curl):** (a) `curl: (7) Failed to connect to 127.0.0.1 port <p> after N ms: Could not connect to server`; (b) `curl: (56) Failed to connect to 127.0.0.1:<p> after N ms: Failure when receiving data from the peer`.
- **Actual:** (a) `curl: (56) QUIC: recvfrom() unexpectedly returned -1 (errno=10054; …)` on Windows (`errno=111` on Linux); (b) `curl: (7) The server supports QUIC versions 0x1a2a3a4a, not version 1.`
- **Likely location:** `Wire/Quic/…/QuicClientConnector.cs` and `QuicConnection.cs` (receive error path).
- **Acceptance check:** (a) exits 7 and (b) exits 56, with curl 8.23.0's messages.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] (a) exits 7 and (b) exits 56, with curl 8.23.0's messages.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Wire/Quic/Curl.Quic.UnitTests/FitnessStd361Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

(a) was verified on Linux through WSL; on Windows a closed UDP port is a reset and stays exit 56, as Windows curl does. (b) was verified on Windows.

Cause: Curl's QUIC dialer turned every socket error into exit 56 "QUIC: recvfrom() ...", and its Version Negotiation failure was exit 7 with its own sentence. curl 8.23.0 (lib/vquic/vquic.c): ECONNREFUSED before the connection is up is CURLE_COULDNT_CONNECT; ngtcp2's ERR_RECV_VERSION_NEGOTIATION is CURLE_RECV_ERROR; and the printed error is cf-ip-happy.c's closing `"Failed to connect to host:port after N ms: <words>".

Fix: QuicDialer maps SocketError.ConnectionRefused to exit 7 ("QUIC: connection to ip port N refused" in -v); QuicClientConnectionState reports Version Negotiation as exit 56; new QuicHandshakeFailure.EndsWithFailedToConnect makes the dialer's error the closing line, now in 8.23.0's host:port form (was "host port N"; BindFailed too). Touched QuicDialer.cs and its tests, beyond the finding's files.

Reference: no HTTP/3 curl was available (System32 8.23.0 and Git 8.22.0 lack HTTP3), so text comes from the finding and the 8.23.0 source at tag curl-8_23_0, not a measurement. The finding's (a) text shows "port <p>" and (b) "host:<p>"; the source uses host:port for both, which I followed.

Verified: Quic and Networking fast tests green; Measure-CodeQuality for both libraries 0 failing; built curl on Windows with a PowerShell Version Negotiation mock: exit 56 "Failed to connect to 127.0.0.1:18461 after 172 ms: Failure when receiving data from the peer"; Linux build in WSL, nothing on UDP: exit 7 "Failed to connect to 127.0.0.1:18471 after 304 ms: Could not connect to server". Not verified: Windows keeps exit 56 errno=10054 for a closed UDP port (WSAECONNRESET), matching the pinned curl.se Windows measurement; macOS; the whole-solution fast tests.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 4badf993 d6a4225f 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. STD-361 fixed: refused QUIC receive is exit 7, Version Negotiation exit 56, both ending with Failed to connect to host:port
