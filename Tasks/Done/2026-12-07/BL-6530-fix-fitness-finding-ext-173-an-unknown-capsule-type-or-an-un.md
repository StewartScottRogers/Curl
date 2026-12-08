---
id: BL-6530
title: Fix fitness finding EXT-173: an unknown capsule type or an unknown Context ID aborts a CONNECT-UDP transfer instead of being dropped
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/CapsuleDatagramChannel.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessExt173Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6530 — Fix fitness finding EXT-173: an unknown capsule type or an unknown Context ID aborts a CONNECT-UDP transfer instead of being dropped

## Goal

EXT-173 from the outside fitness review of 2026-12-07T0124 no longer reproduces: an unknown capsule type or an unknown Context ID aborts a CONNECT-UDP transfer instead of being dropped. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `EXT-173`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against Curl's own documentation, ADRs, help text and the protocol specifications, never against C curl (root `CLAUDE.md`, "Extensions").

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs, Linux) · **Area:** coap and dns through an HTTP proxy
- **Setup:** after the 101, the mock proxy sends either a capsule of type 0x2a, or a DATAGRAM capsule with context ID 1; then it sends the real answer as a DATAGRAM with context ID 0.
- **Repro:** `curl-port -sS -m 15 -x http://127.0.0.1:28080 coap://127.0.0.1:28053/ -w "[%{exitcode}]\n"` (and the same with dns).
- **Expected:** RFC 9297 §3.2: unknown capsule types must be silently dropped. RFC 9298 §4: datagrams with an unknown Context ID are dropped. The real answer is delivered and the exit code is 0.
- **Actual:** coap `curl: (56) CoAP receive failed: An established connection was aborted…`; dns `curl: (56) Recv failure: Connection was aborted`.
- **Likely location:** `CapsuleDatagramChannel`, `DecodeHeader` / `DecodeContextIdAndLength`: any type or context other than 0 is treated as malformed (ADR-0726).
- **Acceptance check:** both cases print the real answer and exit 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] both cases print the real answer and exit 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessExt173Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: `CapsuleDatagramChannel` decoded every tunnel by curl 8.22.0 rules (ADR-0726), so a capsule of another type or a DATAGRAM capsule with Context ID other than 0 failed the receive (exit 56), also for the coap and dns extensions, which RFC 9297 section 3.2 and RFC 9298 section 4 say must be dropped.

Fix: the channel takes `dropsUnknownCapsules`; `TcpConnector.OpenUdpTunnelAsync`'s extension path (`RequiresUpgradeReply`) sets it, so unknown capsules (type, length, body streamed past with a skip counter) and unknown-context datagrams are dropped whole. QUIC through an HTTP proxy keeps curl's strict decode (unit3400 port unchanged). Length-0 DATAGRAM, over-65527 (EXT-167) and oversize datagrams still fail. ADR-0726 amended.

Measured: build -warnaserror clean; Networking.UnitTests 5596 passed; whole-solution fast tests 115 projects passed, none failed; Measure-CodeQuality -Library Curl.Networking.UnitLibrary 100%/100%, 0 failing (the first run caught complexity 12, fixed by splitting the method).

End to end: a PowerShell-free C# mock proxy (101 upgrade, then a type 0x2a capsule, a DATAGRAM with context 1, then the real answer) with the lane-built curl.exe: coap:// printed ok, dns:// printed the answer section, both exit 0.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 60057298 d8341126 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Extension CONNECT-UDP tunnels drop unknown capsules and contexts; coap and dns exit 0 end to end
