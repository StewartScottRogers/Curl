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
completed:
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

- [ ] (a) exits 7 and (b) exits 56, with curl 8.23.0's messages.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Wire/Quic/Curl.Quic.UnitTests/FitnessStd361Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 4badf993 d6a4225f 06ae493a efc6e1b7.
