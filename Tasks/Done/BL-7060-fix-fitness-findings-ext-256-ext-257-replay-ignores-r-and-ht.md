---
id: BL-7060
title: Fix fitness findings EXT-256, EXT-257: --replay ignores -r, and --http-file sends <@ file as text
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/RecordReplay/Curl.Extension.RecordReplay.UnitLibrary/ExchangeKey.cs, Extended/Features/RecordReplay/Curl.Extension.RecordReplay.UnitLibrary/RecordReplayTransferHook.cs, Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitLibrary/HttpFileParser.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-23
---
# BL-7060 — Fix fitness findings EXT-256, EXT-257: --replay ignores -r, and --http-file sends <@ file as text

## Goal

Findings EXT-256, EXT-257 from the outside fitness review of 2026-12-21T1902 no longer reproduce. They are one task because each is a small, Low difference in a related area (Stewart, 2026-12-10: merge the Low findings into clusters).

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### EXT-256: `--replay` answers a different `-r` range with the recorded one

- **Severity / confidence:** Low, Confirmed.
- Repro: `curl --record rec -r 0-4 URL`, then `curl --replay rec -r 5-9 URL`.
- Expected: no match, or the limit stated in help. ADR-1135 leaves request headers out of the key but does not mention ranges.
- Actual: bytes 0-4, exit 0.
- Source: the record-replay key.
- Acceptance: a non-zero exit, or bytes 5-9.

### EXT-257: `--http-file` sends a REST Client `<@ file` body line as text

- **Severity / confidence:** Low, Confirmed.
- Repro: a `.http` file whose body is `<@ body.txt`; `curl --http-file r.http`.
- Expected: the file's content with variables filled in, or an error. ADR-1073 does not list it as left out.
- Actual: the literal `<@ body.txt` is sent, exit 0. Also, `QUERY url` and lower-case `get url` are taken as host names (exit 6).
- Source: `HttpFileParser.cs`.
- Acceptance: the server receives the file's content, or a non-zero exit.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-256's acceptance check holds on the platforms it names.
- [x] EXT-257's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Both reproduced. The exchange key now holds the -r or -C range, so another range is exit 7. --http-file sends <@ file with variables substituted (other <@ forms are exit 2) and reads a method in any case, QUERY included (ADR-1776). Proved on Windows; the code takes no platform branch.

## Log

- 2026-12-21: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 502c7731 23cedc2b be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51282949280 passed on Windows, Linux and quality; macOS tests are skipped
