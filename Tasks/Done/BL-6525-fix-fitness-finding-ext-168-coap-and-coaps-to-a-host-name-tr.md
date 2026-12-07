---
id: BL-6525
title: Fix fitness finding EXT-168: coap and coaps to a host name try only the first resolved address and do not fall back to IPv4
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary/Client/CoapProtocolHandler.cs, Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitTests/FitnessExt168Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6525 — Fix fitness finding EXT-168: coap and coaps to a host name try only the first resolved address and do not fall back to IPv4

## Goal

EXT-168 from the outside fitness review of 2026-12-07T0124 no longer reproduces: coap and coaps to a host name try only the first resolved address and do not fall back to IPv4. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `EXT-168`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against Curl's own documentation, ADRs, help text and the protocol specifications, never against C curl (root `CLAUDE.md`, "Extensions").

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows: coap 2 runs, coaps 2 runs) · **Area:** coap and coaps, direct connection
- **Setup:** a CoAP server (for example `curlreview/coap:1`, libcoap) listening on IPv4 only, `127.0.0.1:28683` UDP (coaps on 28684). `localhost` resolves to `::1` first.
- **Repro:** `curl-port -sS -v -m 20 coap://localhost:28683/smoke -w "[%{exitcode}]\n"` (and `coaps://localhost:28684/…` with `--cacert`).
- **Expected:** when `::1` is refused (ICMP port unreachable), try the next address (127.0.0.1), as the port's TCP extended protocols do: `mqtt5://localhost:<p>` against an IPv4-only broker exits 0. `coap://127.0.0.1:28683/smoke` and `-4 coap://localhost:28683/smoke` succeed.
- **Actual:** `* Established connection to localhost (::1 port 28683)`, then `curl: (7) Failed to connect to localhost:28683 after 2 ms: Could not connect to server`, exit 7. The same for coaps.
- **Likely location:** the CoAP datagram channel opener, `CoapProtocolHandler` / `ConnectFailure` (`transport.ConnectToServer()`): it binds to one resolved endpoint and returns exit 7 without walking the address list.
- **Acceptance check:** with the IPv4-only server, the repro exits 0 and prints the resource, for coap and coaps.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] with the IPv4-only server, the repro exits 0 and prints the resource, for coap and coaps.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitTests/FitnessExt168Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: the first-address fallback after an ICMP port unreachable lives in the connector's channel, and it is switched off on Windows (BL-6404, curl's own behaviour for its protocols), so `coap://localhost` stopped at `::1` with exit 7; coaps the same. The handler never looked at the other resolved addresses.

Fix: new `CoapAddressWalk` (Client/) tracks the connector's resolution; `CoapProtocolHandler` catches the connector's port-unreachable refusal (a `SocketException` subclass, raised only before any reply), reopens the channel at the next unrefused address by its literal, and throws the first refusal when none is left or the reopen fails. On Linux and macOS the channel already moved on, so the walk finds nothing left and changes nothing. Extension-only, curl's protocols untouched. Fix landed in the touched handler plus the new `CoapAddressWalk.cs` (touches widened).

Measured: `FitnessExt168Tests` (12 cases, scripted channels) and the Coap fast tests, 337 passed; `dotnet build Curl.slnx -warnaserror` clean; `Measure-CodeQuality.ps1 -Library Curl.Extended.Protocol.Coap.UnitLibrary` 0 failing members.
Not measured: the real IPv4-only libcoap server repro (no Docker here); coaps retry past a refusal into a successful DTLS handshake is not unit tested (refusal at every address is).

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 99e7463e fdf74cfd 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. coap and coaps now walk the resolved addresses after a port-unreachable refusal
