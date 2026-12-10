---
id: BL-6668
title: Fix fitness finding EXT-197: dns:// and webtransport:// do not try a host name's next address; coap:// does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitLibrary/Session/WebTransportQuicDialer.cs, Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitTests/FitnessExt197Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6668 â€” Fix fitness finding EXT-197: dns:// and webtransport:// do not try a host name's next address; coap:// does

## Goal

EXT-197 from the outside fitness review of 2026-12-10T1200 no longer reproduces: dns:// and webtransport:// do not try a host name's next address; coap:// does. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `EXT-197`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: an extended protocol or extension option, judged against Curl's own documentation, ADRs and the protocol specifications, never against C curl. Where the fix changes documented behaviour, update the ADR or conformance document the finding names.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2+ runs, Linux 6 runs) · **Area:** `dns`, `webtransport` · **Platforms:** Windows, Linux
- **Setup:** `coredns/coredns:1.15.0` with UDP/TCP 53 published on `127.0.0.1:28053` and a hosts entry `1.2.3.4 a.example.test`; for comparison `curlreview/coap:1` on `127.0.0.1:28683/udp`; a webtransport-go server on `127.0.0.1:28433`.
- **Repro:** `curl -sS -m 5 dns://localhost:28053/a.example.test -w "[%{exitcode}]\n"`; the same with `127.0.0.1`; `curl -v coap://localhost:28683/`; `curl -sS webtransport://localhost:28433/echo`; `curl -sS -m 5 dns://127.0.0.1:28499/x` (closed port).
- **Expected:** consistency with the port's coap, whose `-v` shows `::1` refused, then `127.0.0.1`, exit 0. A refused or unreachable address moves on to the next one, as for every curl connection; a closed UDP port fails at once with exit 7.
- **Actual:** Windows dns: `curl: (7) Failed to connect to localhost:28053`, never tries 127.0.0.1. Linux dns: `Established connection to localhost (::1 port 28053)` then `curl: (28) Operation timed out`; the closed port also times out (coap exits 7 at once). Windows webtransport to `localhost`: `curl: (56) Recv failure: Connection was reset` (the server answers on 127.0.0.1). Linux webtransport to a closed port: exit 28. Both protocols work against `127.0.0.1`.
- **Likely location:** the UDP query socket under `Extended/Protocols/DnsQuery/`; `Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitLibrary/Session/WebTransportQuicDialer.cs`. Compare the coap transport, which walks the address list and treats a refused datagram as a connect failure.
- **Acceptance check:** `dns://localhost:28053/a.example.test` prints `1.2.3.4` and exits 0 on both platforms; a closed UDP port exits 7 for dns and webtransport.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] `dns://localhost:28053/a.example.test` prints `1.2.3.4` and exits 0 on both platforms; a closed UDP port exits 7 for dns and webtransport.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitTests/FitnessExt197Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: coap:// walks the resolved addresses (EXT-168) and connects its UDP socket so a closed port is reported on Linux and macOS; dns:// (DnsUdpTransport) and webtransport:// (WebTransportQuicDialer) opened one channel at the first address and never connected it, so Windows ended at ::1 (exit 7 / 56) and Linux waited for the timeout (28).
Fix: CoapAddressWalk moved to Curl.Protocol.Abstractions as DatagramAddressWalk (shared; Coap uses it). DnsUdpTransport and WebTransportQuicDialer now call ConnectToServer and, when a channel's port is unreachable, reopen the next resolved address by literal; with none left the first refusal ends the transfer (exit 7 through the engine).
Tests: DatagramAddressWalkTests (Abstractions), FitnessExt197Tests in DnsQuery.UnitTests and WebTransport.UnitTests (fake connector and channels, no network).

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: d1cc1304 42aca9be 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. dns and webtransport walk the resolved addresses on a refused UDP port, as coap does
