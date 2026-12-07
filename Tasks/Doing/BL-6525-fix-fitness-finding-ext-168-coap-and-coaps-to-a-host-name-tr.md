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
completed:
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

- [ ] with the IPv4-only server, the repro exits 0 and prints the resource, for coap and coaps.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitTests/FitnessExt168Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 99e7463e fdf74cfd 06ae493a efc6e1b7.
