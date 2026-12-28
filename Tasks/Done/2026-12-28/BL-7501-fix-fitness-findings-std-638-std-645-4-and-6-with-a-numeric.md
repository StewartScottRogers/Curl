---
id: BL-7501
title: Fix fitness findings STD-638, STD-645: -4 and -6 with a numeric address, and the CONNECT-UDP User-Agent order
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Documentation/Planning/Decisions/ADR-0143-4-and-6-filter-resolved-names-and-leave-address-literals-alone.md, Documentation/Planning/Decisions/ADR-0968-tftp-under-a-family-choice-filters-an-ip-literal-as-tcp-does.md, Documentation/Planning/Decisions/ADR-1507-tcpconnector-keeps-the-system-resolvers-second-failed-look-up-and-no-doh-one.md, Hosts/Curl/Curl.Console.UnitTests/CurlCompositionProxyTests.cs, Hosts/Curl/Curl.Console.UnitTests/FitnessStd381Tests.cs, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpMasqueRequest.cs, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitTests/TftpHttpProxyTests.cs, Transfer/Networking/Curl.Networking.UnitLibrary/AddressFamilyFilter.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs, Transfer/Networking/Curl.Networking.UnitLibrary/Internals.md, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.DirectConnect.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.NameResolution.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ResolveFailure.cs, Transfer/Networking/Curl.Networking.UnitLibrary/UdpDatagramConnector.cs, Transfer/Networking/Curl.Networking.UnitTests/Cgr186Tests.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd638Tests.cs, Transfer/Networking/Curl.Networking.UnitTests/HttpProxyTunnelTests.cs, Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.OpenUdpTunnel.cs, Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorQuicTests.UdpTunnel.cs, Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorTests.AddressFamily.cs, Transfer/Networking/Curl.Networking.UnitTests/TcpConnectorTests.DnsCache.cs, Transfer/Networking/Curl.Networking.UnitTests/UdpDatagramConnectorLocalBindingTests.cs, Transfer/Networking/Curl.Networking.UnitTests/UdpDatagramConnectorTests.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7501 — Fix fitness findings STD-638, STD-645: -4 and -6 with a numeric address, and the CONNECT-UDP User-Agent order

## Goal

STD-638, STD-645 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### STD-638 [Low] (new): Linux: -4/-6 refuse a numeric address of the other family (URL, proxy or --connect-to)

- Confidence: Confirmed (2+ runs)
- Protocol/area: connect options, Linux (Windows build behaves like curl)
- Repro: HTTP server on 127.0.0.1:P, proxy on 127.0.0.1:Q, server on [::1]:P6. `curl -sS -6 http://127.0.0.1:P/`; `curl -sS -4 http://[::1]:P6/`; `curl -sS -6 -x http://127.0.0.1:Q http://x.test/`; `curl -sS -6 --connect-to ::127.0.0.1:P http://x.test/`
- Expected: exit 0, 200 (curl 8.24.0 ignores -4/-6 for a numeric address).
- Actual: `curl: (7) Failed to connect to 127.0.0.1:P after 0 ms: Could not connect to server`, exit 7, nothing sent.
- Likely location: Curl.Networking TcpConnector, the address-family filter is applied to literal addresses on Linux.
- Acceptance check: all four commands exit 0 on Linux.

### STD-645 [Low] (new): CONNECT-UDP request for TFTP through an HTTP proxy puts `User-Agent` in a different place

- Confidence: Confirmed
- Protocol/area: tftp with `-x http://` proxy
- Repro: `curl -sS -m 4 -x http://127.0.0.1:P tftp://127.0.0.1:Q/f` with a proxy that logs the request.
- Expected (8.24.0): `GET http://P/.well-known/masque/udp/... `, `Host`, `Proxy-Connection`, `Connection: Upgrade`, `Upgrade: connect-udp`, `Capsule-Protocol: ?1`, `User-Agent`.
- Actual: `User-Agent` follows `Host`.
- Likely location: CONNECT-UDP request formatter.
- Acceptance check: identical header order.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-638's acceptance check holds on the platforms it names.
- [x] STD-645's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Done in 13379fb415, d588c205c2, session lane 6, 2026-12-27; ADR-0143 confirmed for every platform, ADR-0968 superseded, ADR-1507 noted.
- STD-638: off Windows the family filter was also applied to numeric addresses, as curl 8.18.0 did. curl 8.24.0 dials them whatever `-4` or `-6` says, so the platform setting is gone. The finding's commands exit 0 on Linux.
- STD-645: `User-Agent` now follows `Capsule-Protocol`. The header order matched curl 8.24.0 for plain, authenticated, HTTP/1.0-proxy, `-A`, IPv6 and HTTP/3 requests.
- The whole gate run and the tests on Windows and Linux passed on GitHub (run 52241201508). Networking's client certificate alert tests ran there only, because of BL-7521.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: d8f48426 65661a11 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-28: Doing -> Done. CI run 52245980753 passed
