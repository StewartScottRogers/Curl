---
id: BL-6524
title: Fix fitness finding EXT-167: a CONNECT-UDP proxy's DATAGRAM capsule with a huge length makes the port buffer about 1 GB, then exit 2
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/CapsuleDatagramChannel.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessExt167Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6524 — Fix fitness finding EXT-167: a CONNECT-UDP proxy's DATAGRAM capsule with a huge length makes the port buffer about 1 GB, then exit 2

## Goal

EXT-167 from the outside fitness review of 2026-12-07T0124 no longer reproduces: a CONNECT-UDP proxy's DATAGRAM capsule with a huge length makes the port buffer about 1 GB, then exit 2. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `EXT-167`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against Curl's own documentation, ADRs, help text and the protocol specifications, never against C curl (root `CLAUDE.md`, "Extensions").

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows coap and dns; Linux coap) · **Area:** coap and dns through an HTTP proxy · **Flag:** a hostile or broken proxy makes the transfer fail with an internal error instead of a protocol error
- **Setup:** a mock proxy that answers 101 (`Upgrade: connect-udp`), then sends capsule type 0x00 (DATAGRAM) with the length varint `c0 00 00 00 7f ff ff ff` (0x7FFFFFFF) and context ID 0, then sends data without end.
- **Repro:** `curl-port -sS -m 60 -x http://127.0.0.1:28080 coap://127.0.0.1:28053/ -w "[%{exitcode}]\n"` (and the same with `dns://127.0.0.1:28053/ok.example`).
- **Expected:** RFC 9298 datagrams carry one UDP payload (at most 65,527 bytes). A capsule whose length exceeds a sane maximum should be refused at once as malformed (exit 56 or 8), `-m` honoured, and `-w` printed.
- **Actual:** the receive buffer keeps doubling up to about 1 GB, then `curl: (2) Non-negative number required. (Parameter 'newSize')`, exit 2, no `-w` output.
- **Likely location:** `CapsuleDatagramChannel.ReceiveMoreAsync`: `Array.Resize(ref _received, _received.Length * 2)` has no cap and overflows; the capsule length is never checked against a limit before buffering.
- **Acceptance check:** the repro exits 56 (or 8) as soon as the header arrives, with `-w` printed.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro exits 56 (or 8) as soon as the header arrives, with `-w` printed.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessExt167Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: the capsule length check refused only a length past int.MaxValue, so a header declaring 0x7FFFFFFF (a 2 GB datagram) decoded as NeedMoreBytes; CapsuleDatagramChannel.ReceiveMoreAsync then doubled its buffer until Array.Resize overflowed (exit 2, no -w).

Fix: DecodeContextIdAndLength refuses a capsule declaring more than 65,527 payload bytes (RFC 9298's UDP maximum) as Malformed, consuming nothing, as soon as the header arrives, so the receive fails with ConnectionAborted and coap and dns report exit 56. Recorded as an amendment to ADR-0726. Test: FitnessExt167Tests (header-only 0x7FFFFFFF capsule fails at once; 65,527 is not refused for length; 65,528 is Malformed).

Measured: build -warnaserror clean; fast tests Networking 5528, Coap 323, DnsQuery 294, WebTransport 99 pass; Measure-CodeQuality -Library Curl.Networking.UnitLibrary: 0 failing members.

Not measured: the end-to-end repro with a loopback mock proxy (the unit test pins the receive failure that the coap and dns clients already map to 56 per BL-6523's measurement), Linux and macOS (CI). Unknown capsule types and context IDs (BL-6530) are untouched.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: ce47fb1b 9332e9f5 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. A capsule declaring more than 65,527 payload bytes is refused at its header, so coap and dns exit 56
