---
id: BL-7050
title: Fix fitness findings STD-572, EXT-265: proxy_used is 0 for WebSocket, DICT and extended schemes through a proxy
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsProtocolHandler.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/TransferReport.cs, CommandLine/Output/Curl.Output.UnitLibrary/TransferWriteOutVariables.cs]
requirement: none
created: 2026-12-21
completed:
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

## Acceptance criteria

- [ ] STD-572's acceptance check holds on the platforms it names.
- [ ] EXT-265's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-21: Created.
