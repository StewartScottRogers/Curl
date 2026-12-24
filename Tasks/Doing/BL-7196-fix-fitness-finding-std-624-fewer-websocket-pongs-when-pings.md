---
id: BL-7196
title: Fix fitness finding STD-624: Fewer WebSocket pongs when pings arrive one byte at a time
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsFrameReceiver.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7196 — Fix fitness finding STD-624: Fewer WebSocket pongs when pings arrive one byte at a time

## Goal

Finding STD-624 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-624 [Low] (new): Fewer WebSocket pongs when pings arrive one byte at a time

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity / confidence:** Low / Confirmed on Windows, 3 of 3. The Linux mock run matched curl. **Area:** WebSocket.
- **Set-up:** Autobahn 25.10.1 fuzzing server on P, case 2.11 (ten pings, sent in one-byte pieces).
- **Repro:** `curl -sS -m 10 "ws://127.0.0.1:P/runCase?case=27&agent=x"`
- **Expected:** exit 0; ten pongs.
- **Actual:** exit 28. Against a mock sending the same bytes, the port sent 2 pongs and curl sent 10.
- **Note:** RFC 6455 allows answering only the latest ping, so this is a difference from curl, not a protocol error.
- **Likely source:** pong merging in `WsFrameReceiver.cs`, near lines 46 and 231.
- **Acceptance check:** case 2.11 passes with the repro.

## Acceptance criteria

- [ ] STD-624's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 03eefad5 be179a8f 06ae493a c271975f efc6e1b7.
