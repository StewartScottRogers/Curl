---
id: BL-7474
title: Fix fitness finding STD-630: --proxy-header is ignored on an HTTP/2 proxy CONNECT
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/Http2ProxyTunnelConnection.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7474 — Fix fitness finding STD-630: --proxy-header is ignored on an HTTP/2 proxy CONNECT

## Goal

STD-630 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### STD-630 [Medium] (new): --proxy-header is ignored on an HTTP/2 proxy CONNECT

- Confidence: Confirmed
- Protocol/area: HTTPS proxy with --proxy-http2, Windows and Linux
- Repro: a TLS proxy offering ALPN h2 that logs the CONNECT header fields and tunnels (python3-h2, about 30 lines). `curl -sS -p -x https://127.0.0.1:PP --proxy-insecure --proxy-http2 --proxy-header "X-A: 1" --proxy-header "Proxy-Authorization: Bearer tok" --proxy-header "User-Agent: zz" http://127.0.0.1:P/`
- Expected (curl 8.24.0 log): {':method':'CONNECT', ':authority':'127.0.0.1:P', 'x-a':'1', 'proxy-authorization':'Bearer tok', 'user-agent':'zz'}
- Actual: {':method':'CONNECT', ':authority':'127.0.0.1:P', 'user-agent':'curl/8.24.0'}: every --proxy-header is dropped, so a proxy that needs a token header rejects the tunnel. Exit 0 against a proxy that does not check. HTTP/1.1 CONNECT sends them.
- Likely location: the HTTP/2 CONNECT request builder (Curl.Networking, Http2ProxyTunnelConnection or its caller).
- Acceptance check: the logged CONNECT holds all three fields.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-630's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

Measured 2026-12-27, curl 8.24.0 (official Windows build) and the published Curl against a logging HTTP/2 TLS proxy on this computer, 27 cases: the CONNECT fields and their order are now the same in all (the review's three, User-Agent replaced, emptied and removed, -U with a Proxy-Authorization given or removed, 
ame; and 
ame:, Host and connection fields, TE, -H, --suppress-connect-headers). curl builds the HTTP/1.1 CONNECT and converts it, and so does Curl now. There is no HTTP/3 proxy route (--proxy-http3 is refused), and CONNECT-UDP goes over HTTP/1.x only, where the proxy headers were already sent.

Full gates: GitHub run 52217934477 passed.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: a1134a8d 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52222367028 passed
