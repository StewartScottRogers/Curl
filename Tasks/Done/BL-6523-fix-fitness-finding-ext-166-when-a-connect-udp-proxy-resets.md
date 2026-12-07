---
id: BL-6523
title: Fix fitness finding EXT-166: when a CONNECT-UDP proxy resets the tunnel, coap and dns exit 2 and print no `-w` output
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/CapsuleDatagramChannel.cs, Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Client/CoapExchange.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessExt166Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6523 — Fix fitness finding EXT-166: when a CONNECT-UDP proxy resets the tunnel, coap and dns exit 2 and print no `-w` output

## Goal

EXT-166 from the outside fitness review of 2026-12-07T0124 no longer reproduces: when a CONNECT-UDP proxy resets the tunnel, coap and dns exit 2 and print no `-w` output. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `EXT-166`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against Curl's own documentation, ADRs, help text and the protocol specifications, never against C curl (root `CLAUDE.md`, "Extensions").

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows 3+ runs, Linux) · **Area:** coap and dns through an HTTP proxy (CONNECT-UDP)
- **Setup:** a mock HTTP proxy on `127.0.0.1:28080` that answers the CONNECT-UDP request with `HTTP/1.1 101 Switching Protocols`, `Connection: Upgrade`, `Upgrade: connect-udp`, then closes the TCP connection with a reset (SO_LINGER 0). Same result if it first sends a capsule header claiming more bytes than it sends, then resets. A CoAP or DNS target on `127.0.0.1:28053` (it receives nothing).
- **Repro:**
  - `curl-port -sS -m 15 -x http://127.0.0.1:28080 coap://127.0.0.1:28053/ -w "[%{exitcode}]\n"`
  - `curl-port -sS -m 15 -x http://127.0.0.1:28080 dns://127.0.0.1:28053/ok.example -w "[%{exitcode}]\n"`
- **Expected:** a receive failure, exit 56, with the `-w` output printed: that is what the port does when the proxy closes normally (FIN) after the 101 (`Connection was reset`, exit 56), and what webtransport does on the same reset.
- **Actual:** `curl: (2) Unable to read data from the transport connection: An existing connection was forcibly closed by the remote host..`, exit 2 (FAILED_INIT), and no `-w` output.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/CapsuleDatagramChannel.cs`, `ReceiveMoreAsync`: the IOException from the TCP read is not mapped. `Extended/Protocols/Coap/…/Client/CoapExchange.cs` (around lines 205 and 218) catches only `SocketException`; the dns client has the same gap.
- **Acceptance check:** both repros print `curl: (56) …` and `[56]`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] both repros print `curl: (56) …` and `[56]`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessExt166Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: a TCP reset after the 101 makes the tunnel read throw IOException (inner SocketException ConnectionReset); CapsuleDatagramChannel.ReceiveMoreAsync mapped only a FIN (read of 0), so the IOException escaped the coap and dns clients (which catch SocketException only) as an unhandled error: exit 2, no -w.

Fix: CapsuleDatagramChannel.ReadFromTunnelAsync turns an IOException from the tunnel read into SocketException(ConnectionReset), the same failure a FIN gives, once in the channel for every caller. Test: FitnessExt166Tests.

Measured: with a PowerShell loopback proxy (101 then LingerState 0 reset) the Debug curl.exe prints `curl: (56) CoAP receive failed: ...` and `[56]` for coap, and `curl: (56) Recv failure: Connection was reset` and `[56]` for dns. Networking (5525), Coap (323), DnsQuery (294), WebTransport (99) fast tests pass; build -warnaserror clean; Measure-CodeQuality -Library Curl.Networking.UnitLibrary: 0 failing members.

Not measured: Linux and macOS (CI). Capsule-length (BL-6524) and unknown capsule type (BL-6530) cases are untouched; only ReceiveMoreAsync's read changed.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: fd09ee74 34b5aef1 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Tunnel reset now maps to receive failure exit 56 with -w printed
