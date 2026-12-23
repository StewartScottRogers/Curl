---
id: BL-7154
title: Fix fitness finding STD-607: A failed resume (416) is reported as success
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpDownloadConditions.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7154 — Fix fitness finding STD-607: A failed resume (416) is reported as success

## Goal

Finding STD-607 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-607 [High] (new): A failed resume (416) is reported as success

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- **Severity:** High (wrong result with exit 0; the user keeps a wrong file and is told it is complete). **Confidence:** Confirmed, on both platforms and over many `Content-Range` forms. **Area:** `-C`. **Platforms:** Windows, Linux.
- **Set-up:** a server with a 10-byte `/file`. For a range starting past the end it answers `416` with `Content-Range: bytes */10`.
- **Repro 1:** `printf 'OLD VERSION, LONGER' > big; curl -sS -C - -o big U/file`. The same with `-f`.
- **Expected 1:** `curl: (33) Cannot resume: remote file size differs from offset`, exit 33.
- **Actual 1:** no message, exit 0.
- **Repro 2:** `printf 0123456789 > eq; curl -sS --fail-with-body -C - -o eq U/file`
- **Expected 2:** `curl: (22) The requested URL returned error: 416`, exit 22. 8.23.0 does the same.
- **Actual 2:** exit 0.
- **Notes:**
  - When the sizes are equal, curl exits 0 without a fail option and with `-f`; the port matches.
  - When the size is unknown (`bytes */*`), curl also exits 0.
  - With exit 33 and `-i`, curl writes no header lines after the status line.
  - Repro 1 is new in 8.24.0 ("http: check remote size on resume after 416"). The port's `Curl-8.24.0-Fixes.md` lists that fix as passing.
- **Likely source:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpDownloadConditions.cs`. `DecideResume` returns `NothingLeftToResume` for every 416, and `IsResumeAlreadyComplete` excuses `--fail-with-body`.
- **Acceptance:** repro 1 exits 33 with and without `-f`. Repro 2 exits 22. An equal size without `--fail-with-body` exits 0.
- **Also seen by a second reviewer** with nginx as the server: the local file was the remote file plus five bytes, and `-C 10240`, `-f` and `--fail-with-body` differ in the same way.
- **Second check by the orchestrator:** both repros were run twice on Windows and twice on Linux; official curl 8.24.0 on Windows exits 33 and 22.

## Acceptance criteria

- [ ] STD-607's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: a1af5bb7 be179a8f 06ae493a c271975f efc6e1b7.
