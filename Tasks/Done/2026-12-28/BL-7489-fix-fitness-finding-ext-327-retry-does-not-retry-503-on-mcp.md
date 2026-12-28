---
id: BL-7489
title: Fix fitness finding EXT-327: --retry does not retry 503 on mcp, signalr and socketio
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/TransferRetrier.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7489 — Fix fitness finding EXT-327: --retry does not retry 503 on mcp, signalr and socketio

## Goal

EXT-327 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-327 [Low] (new): --retry does not retry 503 on mcp, signalr and socketio

- Confidence: Confirmed (Windows)
- Protocol/area: mcp, signalr, socketio
- Repro: a server answering every request `HTTP/1.1 503`, `Retry-After: 1`, `Content-Length: 0`. `curl -sS --retry 1 --retry-delay 1 -f mcp://127.0.0.1:P/mcp` (also signalr://.../h, socketio://.../); count requests. Compare `http://127.0.0.1:P/`.
- Expected: two requests, as http (and s3, gs, az, oci) make.
- Actual: one request; `curl: (8) The server answered with status 503.`, `(8) SignalR: The negotiate request failed with HTTP status 503.`, `(22) Refused WebSocket upgrade: 503`.
- Likely location: TransferRetrier.IsTransientHttpError (accepts http, https and the storage schemes only).
- Acceptance check: the server logs two requests for each.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-327's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Lane 2: the fix is in the three protocols (report AnsweredOverHttp, status and headers on a refused status, including the SignalR and Socket.IO upgrades) and TransferRetrier (exit 8 counts when AnsweredOverHttp); wider than `touches`. Repro run with a built curl against a loopback server answering 503: two requests on mcp, signalr and socketio.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 092efad6 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-28: Doing -> Done. CI run 52239115230 passed
