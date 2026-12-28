---
id: BL-7479
title: Fix fitness finding EXT-311: coap, webtransport and dns ignore --interface, --local-port and --unix-socket
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitLibrary/Session/WebTransportQuicDialer.cs, Extended/Protocols/DnsQuery/Curl.Extended.Protocol.DnsQuery.UnitLibrary/Transport/Udp/DnsUdpTransport.cs, Extended/Protocols/DnsQuery/Curl.Extended.Protocol.DnsQuery.UnitLibrary/Transport/Quic/DnsQuicTransport.cs, Extended/Protocols/Coap/Curl.Extended.Protocol.Coap.UnitLibrary]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7479 — Fix fitness finding EXT-311: coap, webtransport and dns ignore --interface, --local-port and --unix-socket

## Goal

EXT-311 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-311 [Medium] (new): coap, coaps, webtransport and dns (udp, quic) ignore --interface, --local-port and --unix-socket

- Confidence: Confirmed (coap: Windows and Linux; coaps, webtransport, dns: Windows)
- Protocol/area: the UDP extended protocols
- Repro: with any CoAP server on 127.0.0.1:P: `curl -sS --interface nosuchif0 coap://127.0.0.1:P/x`; `curl -sS --local-port 26900 coap://127.0.0.1:P/x` (server logs the source port); `curl -sS --unix-socket /no/sock coap://127.0.0.1:P/x`. With a WebTransport server: `curl -k -d x --interface nosuchif0 webtransport://127.0.0.1:Q/x`. With a DNS server: `curl -sS --interface nosuchif0 dns://127.0.0.1:R/a.com` (and `--dns-transport quic`).
- Expected: exit 45 (`Failed binding local connection end`) as `--dns-transport tcp`, s3, mcp, grpc, smb, socketio and signalr give for the same bad interface, and as the port's HTTP/3 does (ADR-0292: QUIC's socket binds as --interface and --local-port ask). --unix-socket should be used or refused.
- Actual: exit 0, the reply is printed. Traffic leaves by the default route although the user pinned an interface (for example a VPN); the source port is an ephemeral one, not 26900. --unix-socket is ignored by coap, webtransport and dns over quic (dns udp/tcp exit 7).
- Likely location: the datagram dialers (CoapBlockwiseTransfer's channel, WebTransportQuicDialer, DnsUdpTransport, DnsQuicTransport) do not receive the local-binding options.
- Acceptance check: each repro with a bogus interface exits 45, and --local-port 26900 makes the server see source port 26900.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-311's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Build, fast tests and the four quality gates proven by GitHub CI run 52224958799 (success), which held this task's commits and the branch tests added for the gates.

- Fixed by the BL-7477 commit: coap, coaps, webtransport and dns open their channels through UdpDatagramConnector, which now binds --interface and --local-port and refuses --unix-socket. Tests: UdpDatagramConnectorLocalBindingTests and UdpDatagramConnectorLocalEndCompositionTests.
- Checked with the published binary on Windows and Linux: all five give exit 45 for a bad interface, source port 26900 for --local-port 26900 and exit 7 for --unix-socket.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 350298ba 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52232744538 passed
