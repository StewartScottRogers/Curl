---
id: BL-7050
title: Fix fitness findings STD-572, EXT-265: proxy_used is 0 for WebSocket, DICT and extended schemes through a proxy
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary, Transfer/Engine/Curl.Engine.UnitTests/ConnectionEndPointRecorderUsedProxyTests.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-24
---
# BL-7050 — Fix fitness findings STD-572, EXT-265: proxy_used is 0 for WebSocket, DICT and extended schemes through a proxy

## Goal

Findings STD-572, EXT-265 from the outside fitness review of 2026-12-21T1902 no longer reproduce. They are one task because each is a small, Low difference in a related area (Stewart, 2026-12-10: merge the Low findings into clusters).

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### STD-572: `%{proxy_used}` is 0 for WebSocket through a proxy

- **Severity / confidence:** Low / Confirmed. **Area:** `-w`. **Platform:** Windows and Linux.
- **Repro:** `curl -sS -m 5 -x http://127.0.0.1:P -w "%{proxy_used}\n" ws://127.0.0.1:P2/` (any CONNECT proxy; also wss through an HTTPS h2 proxy)
- **Expected:** `1`. **Actual:** `0`.
- **Likely source:** the transfer report built in `WsProtocolHandler`.
- **Acceptance check:** the repro prints `1`.
- **Also:** `dict://` through a proxy prints 0 where curl 8.24.0 prints 1.

### EXT-265: `%{proxy_used}` is 0 for transfers that went through a proxy

- **Severity / confidence:** Low, Confirmed.
- **Area / platform:** seen for every extended scheme that completed through a proxy (Windows); redis and smb rechecked on Linux.
- **Set-up:** an HTTP CONNECT proxy on P, Redis on P2.
- **Repro:** `curl -sS -x http://127.0.0.1:P redis://127.0.0.1:P2/0/PING -w '%{proxy_used}'`
- **Expected:** 1. The proxy log shows the CONNECT. The port prints 1 for `http://` and `ftp://` through the same proxy.
- **Actual:** `PONG` and 0.
- **Note for Part A:** `dict://` through the port also prints 0, where the reference curl 8.24.0 prints 1. The cause is probably shared.
- **Acceptance check:** the repro prints 1, and 0 without `-x`.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

The review of 2026-12-23T0615, run against `23b14fca0e` (`v0.4.0-preview.30`), found them again. Its newer wording, verbatim, wins where the two differ:

### Newer wording: STD-572 [Low] (NOT FIXED): `%{proxy_used}` is 0 for WebSocket through a proxy

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity:** Low. **Area:** `-w`. **Set-up:** any CONNECT proxy on P, WebSocket server on P2.
- **Repro:** `curl -sS -m 5 -x http://127.0.0.1:P -w "%{proxy_used}" ws://127.0.0.1:P2/`
- **Expected:** `1`. **Actual:** `0`. wss through an HTTP/2 proxy does the same.
- **Also, Windows:** `%{proxy_ssl_verify_result}` is 0 with `--proxy-insecure`; curl gives 18.
- **Source:** the transfer report in `WsProtocolHandler`.
- **Acceptance check:** prints `1`.

### Newer wording: EXT-265 [Low] (NOT FIXED): `%{proxy_used}` is 0 for extended protocols through a proxy

- **Notation:** `curl` is the .NET build. Win = Windows build (Schannel); Lin = Linux build (OpenSSL).
- **Severity / confidence:** Low, Confirmed (Win)
- **Area:** `-w`
- **Set-up:** A Redis server on R and an HTTP CONNECT proxy on X.
- **Repro:** `curl -x http://127.0.0.1:X redis://127.0.0.1:R/0/PING -w '%{proxy_used}'`
- **Expected:** `PONG` and `1`, as `http://` through a proxy prints.
- **Actual:** `PONG` and `0`, although the proxy carried the connection. The same for `nats://` and for `socks5h://`.
- **Likely source:** The connection facts that extended protocol handlers report to the write-out.
- **Acceptance:** The repro prints `1`, and prints `0` without `-x`.

## Acceptance criteria

- [x] STD-572's acceptance check holds on the platforms it names.
- [x] EXT-265's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: only the HTTP and TFTP handlers put `UsedProxy` on their report. The engine's recording connector, which every handler (extensions included) connects through, now marks a transfer whose connect target names a proxy, before the connect, so a failed one counts too. No handler changed.
- Measured with curl 8.24.0 (Windows): 1 for dict, ws, gopher (with and without -p), smtp (tunnel refused), pop3, mqtt, socks4, socks5h, --preproxy alone and an unreachable proxy; 0 with --noproxy. The built curl prints the same; on Linux (dotnet/sdk:10.0 container) it prints 1 through an unreachable proxy and 0 direct.
- The newer wording's `proxy_ssl_verify_result` point is not a WebSocket difference and is not changed: Curl on Windows answers 0 under --proxy-insecure for http:// as for ws://, which is its Schannel behaviour (`CreateTransports_SelfSignedProxyUnderProxyInsecure_RecordsProxySslVerifyResult18OffWindows` pins 18 elsewhere); the finding compared with the LibreSSL build.
- Commit: the fix(engine) BL-7050 commit. Engine 3725, Conformance 4713, Conformance.Extended 1753, Extension.Composition 99, Console 4012, Libcurl 1619 passed on Windows; Engine 3715 on Linux; Curl.Engine.UnitLibrary 0 failing members.

## Log

- 2026-12-21: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 0cb78191 5ee339a7 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-24: Doing -> Done. CI run 51678646789 passed
