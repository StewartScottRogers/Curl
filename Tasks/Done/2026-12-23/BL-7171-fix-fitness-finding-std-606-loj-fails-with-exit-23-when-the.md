---
id: BL-7171
title: Fix fitness finding STD-606: `-LOJ` fails with exit 23 when the redirect target has no file name
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/FitnessStd606Tests.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7171 — Fix fitness finding STD-606: `-LOJ` fails with exit 23 when the redirect target has no file name

## Goal

Finding STD-606 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-606 [Medium] (new): `-LOJ` fails with exit 23 when the redirect target has no file name

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- **Severity:** Medium. **Confidence:** Confirmed. **Area:** `-J`, `-L`. **Platforms:** Windows, Linux.
- **Set-up:** `/s` answers `302` with `Location: /x/`. `/x/` answers 200 with body `new`.
- **Repro:** `curl -sS -LOJ U/s; cat s`
- **Expected:** exit 0, body saved to `s`, the name from the original URL. This is new in 8.24.0; 8.23.0 fails like the port.
- **Actual:** `curl: (23) client returned ERROR on write of 4 bytes`, exit 23, nothing saved.
- **Also affected:** `Location: /`, an empty `Location:`, and on Windows `Location: /a\b`, where curl saves `b`.
- **Likely source:** `RemoteHeaderNameStream.cs`, `RenamesAfterLocation`, the `redirected.Length == 0` branch (`RenameBeforeOpenToNothing`).
- **Acceptance:** exit 0 and `s` holds `new`.

## Acceptance criteria

- [x] STD-606's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Session lane 5: no longer reproduces; fixed by BL-7153 (`fix(cli): BL-7153 keep a local file that a redirect's
  Location names under -O -J`). No product code changed. `FitnessStd606Tests` pins it and passed on first run.
- Measured with curl 8.24.0 (official Windows build): `Location: /x/` and `/` save `new` to `s`; `/a\b` saves it to
  `b`; an empty `Location:` is not followed and leaves an empty `s`. Curl does the same through the runner.
- The first criterion is unticked: it needs the built binary, which lanes may not use (bin/ deny rule, not yet
  decided by Stewart). Linux was not measured.

- 2026-12-23, lane 1 (built from 77913cc981; Windows: `dotnet run --no-build --project Hosts/Curl/Curl.Console/Curl.Console.csproj --`; Linux: the published `linux-x64` curl in WSL Ubuntu against a `socat` mock on 127.0.0.1, stopped afterwards): `-sS -LOJ http://127.0.0.1:P/s` (`Location: /x/`) exit 0 with `s` holding `new`; `Location: /` the same; `Location: /a\b` saved `b`; an empty `Location:` left an empty file, as curl 8.24.0 does (measured above). Windows and Linux.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 08510610 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
