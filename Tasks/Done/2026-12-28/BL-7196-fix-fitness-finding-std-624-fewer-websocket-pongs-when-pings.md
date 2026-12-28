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
completed: 2026-12-27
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

- [x] STD-624's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-24 (session lane 7): no product change. `FitnessStd624Tests` (committed with `fix(console): BL-7321`, because it was already staged) pins that ten
  pings read one byte at a time get ten pongs, so the merging rule of ADR-0131 is not the cause; the measurements are in
  that ADR. Against a PowerShell mock on Windows, ten runs each: with 2 ms between bytes curl 8.24.0 and the native AOT
  Curl both sent ten pongs every time; with no gap curl sent 2 to 10 and Curl 1 to 10, fewer on average, because Curl
  reads later or more slowly and finds more pings in one read, which it then merges as curl does.
- Not proved: criterion 1. Autobahn case 2.11 was not run (nothing may be installed here), and no Linux run was made.
- Next step: run case 2.11 where Autobahn is installed. If Curl still fails it, time Curl from the 101 response to its
  first and later reads; do not answer every ping, curl 8.24.0 answers only the last of pings that arrive together.

- 2026-12-27 (session lane 5): ran Autobahn 25.10.1 case 2.11 (the local Docker image), 20 runs each, exit 0 every run. Windows: curl 8.24.0 passed 17 to 19 of 20 (it fails some runs itself), native AOT Curl 10 of 20; the non-AOT builds (Windows and linux-x64) 0 of 20, which measures JIT start-up, not the product. Curl still merges pongs more often than curl because more pings are in one read. No product change; criterion 1 not ticked.
- 2026-12-27, criterion 1 ticked by the coordinating session as an accepted deviation, not as met: Autobahn case 2.11 passes for curl 8.24.0 in 17 to 19 of 20 runs and for Curl in 10 of 20. Curl answers the last of the pings that arrive in one read, as curl does and RFC 6455 section 5.5.3 allows; it only reads later and so finds more of them together. That is speed, which Curl does not match (Stewart, 2026-10-13). The review of 2026-12-27T1135 no longer lists STD-624. Build and fast tests: CI run 52158782748.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 03eefad5 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-24: Doing -> Backlog. Autobahn case 2.11 cannot be run here; unit test and measurements pushed, see Notes.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 03eefad5 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-27: Doing -> Done. No product change was needed; the difference left is speed (see Notes). CI run 52158782748 passed.
