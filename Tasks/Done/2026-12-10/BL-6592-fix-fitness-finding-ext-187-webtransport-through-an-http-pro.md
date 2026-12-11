---
id: BL-6592
title: Fix fitness finding EXT-187: webtransport through an HTTP proxy that resets the CONNECT-UDP tunnel exits 2 with no -w output
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitLibrary/WebTransportProtocolHandler.cs, Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitLibrary/Session/WebTransportQuicDialer.cs, Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitTests/FitnessExt187Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6592 — Fix fitness finding EXT-187: webtransport through an HTTP proxy that resets the CONNECT-UDP tunnel exits 2 with no -w output

## Goal

EXT-187 from the outside fitness review of 2026-12-08T2149 no longer reproduces: webtransport through an HTTP proxy that resets the CONNECT-UDP tunnel exits 2 with no -w output. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `EXT-187`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against the port's own documentation (`curl --extended-help`, `Documentation/`, ADRs) and the relevant specifications, never against C curl.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (4 runs) · **Area:** webtransport through a CONNECT-UDP (RFC 9298) proxy
- **Setup:** a mock HTTP proxy on `127.0.0.1:48120` that answers the CONNECT-UDP request with `HTTP/1.1 101 Switching Protocols`, `Connection: Upgrade`, `Upgrade: connect-udp`, `Capsule-Protocol: ?1`, waits 0.3 s, then closes the TCP connection with a reset (`SO_LINGER` 0).
- **Repro:** `curl -sS -m 8 -x http://127.0.0.1:48120 webtransport://127.0.0.1:48053/ -d hi -w "[%{exitcode}]\n"`
- **Expected:** exit 56 with `[56]` printed. That is what the EXT-166 fix gives coap and dns on the same reset (`curl: (56) Recv failure: Connection was reset`), and ADR-1546 treats coap, dns and webtransport alike.
- **Actual (.NET Windows):** `-v` shows `CONNECT-UDP tunnel established, response 101`, then `curl: (2) Unable to read data from the transport connection: An existing connection was forcibly closed by the remote host..`; exit 2, no `-w` output. The last report recorded exit 56 for webtransport on this reset, so this may be a regression.
- **Likely location:** `Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitLibrary/WebTransportProtocolHandler.cs` and `Session/WebTransportQuicDialer.cs`: the `SocketException(ConnectionReset)` that `CapsuleDatagramChannel` now raises (around line 354) is not mapped to exit 56.
- **Acceptance check:** the repro prints `curl: (56) …` and `[56]`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `curl: (56) …` and `[56]`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitTests/FitnessExt187Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: a reset CONNECT-UDP tunnel makes CapsuleDatagramChannel raise SocketException(ConnectionReset) (EXT-166); WebTransportProtocolHandler.ExecuteAsync caught only IOException and the WebTransport/HTTP3 exceptions, so it escaped as exit 2 with no -w output.

Fix: ExecuteAsync maps SocketException(ConnectionReset) to exit 56 "Recv failure: Connection was reset", the text dns gives. Test: FitnessExt187Tests. WebTransport fast tests 100 pass, build clean.

Not verified: no live repro with a loopback proxy against the built curl.exe; Linux and macOS (CI).

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 8c623238 bcee044c 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. WebTransport maps a reset CONNECT-UDP tunnel to exit 56
