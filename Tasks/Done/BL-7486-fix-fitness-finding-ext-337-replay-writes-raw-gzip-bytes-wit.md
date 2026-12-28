---
id: BL-7486
title: Fix fitness finding EXT-337: --replay writes raw gzip bytes with --compressed
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/RecordReplay/Curl.Extension.RecordReplay.UnitLibrary/RecordReplayTransferHook.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7486 — Fix fitness finding EXT-337: --replay writes raw gzip bytes with --compressed

## Goal

EXT-337 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-337 [Low] (new): `--replay` ignores `--compressed` and writes the raw gzip bytes

- Confidence: Confirmed
- Protocol/area: --record/--replay
- Repro: server answers `GET /gz` with `Content-Encoding: gzip` whether asked or not. `curl -sS --record rr URL/gz -o o` (43 raw bytes, as curl does) then `curl -sS --replay rr --compressed URL/gz -o o2`
- Expected: o2 is decoded (23 bytes), as the same command against the server.
- Actual: o2 holds the 43 gzip bytes, exit 0.
- Likely location: RecordReplayTransferHook.ReplayAsync (no content decoding on replay).
- Acceptance check: o2 equals the output of `curl --compressed URL/gz`.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-337's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

A recording keeps the body as sent, and a replay under `--compressed` decodes it with the HTTP handler's decoder,
which the host lends the hook (`TransferHookServices.ContentDecoding`, `HttpRecordedContent`). Checked end to end on
Windows: the replayed file equals `curl --compressed`'s, from a raw and from a `--compressed` recording.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: a5daea39 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52198060877 passed
