---
id: BL-7157
title: Fix fitness finding STD-619: After a redirect, an upload from stdin is sent again empty, with exit 0
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/IRewindableUpload.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7157 — Fix fitness finding STD-619: After a redirect, an upload from stdin is sent again empty, with exit 0

## Goal

Finding STD-619 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-619 [High] (new): After a redirect, an upload from stdin is sent again empty, with exit 0

- **Notation:** `P` and `P2` are local ports. "curl" and "Expected" are curl 8.24.0 run with the same arguments; "port" is the .NET build. A mock is a small scripted server that sends the bytes described.
- **Severity / confidence:** High (silent data loss) / Confirmed. **Area:** redirects, `-T`.
- **Platforms:** Linux with `-T -` and `-T .`; Windows with `-T .` only. On Windows with `-T -`, curl also sends an empty body and the port matches.
- **Set-up:** HTTP server on P that answers `PUT /s` with 307 and `Location: /end`, and 200 on `/end`. 300, 301, 302 and 308 do the same.
- **Repro:** `printf stdin | curl -sS -L -T - -w "[%{http_code} %{exitcode}]" http://127.0.0.1:P/s`
- **Expected:** `[307 65]`, `curl: (65) seek callback returned error 2`, no second request.
- **Actual:** a second `PUT /end` with an empty chunked body, `[200 0]`, no error. The server stores an empty file. `-H "Expect:"` gives the same result.
- **Likely source:** `Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs` and `IRewindableUpload.cs`.
- **Acceptance check:** the repro exits 65 and the server sees one request.
- **Second check by the orchestrator:** reproduced twice on Linux for `-T -` and `-T .`; curl 8.24.0 exits 65 without a second request.

## Acceptance criteria

- [x] STD-619's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed by session lane 5 on 2026-12-23, commit `fix(redirects): BL-7157 end with exit 65 when curl could not rewind a stdin upload`; ADR-1805.

- Cause: the redirect resent an upload that had already been read and could not go back to its start, so the second body was empty.
- Now, as measured on curl 8.24.0: `-T -` from a pipe on Linux and `-T .` on Windows and Linux end with exit 65 and no second request, once the body has been read. A file redirected into standard input is rewound and sent whole again; `-T .` on Windows is the exception, because curl reads it through a socket. `-T -` from a pipe on Windows still resends an empty body with exit 0, because curl does.
- Found while measuring: with `--limit-rate` a redirected file was resent empty. It is now sent whole, as curl does.
- The built Curl gives curl 8.24.0's exit codes, `-w` values and requests in all 29 measured cases on Windows and 18 on Linux (on the .NET runtime), and in the `--limit-rate` file case on Windows. macOS was not run.
- Still different, filed as follow-ups: the order of two `-v` lines (BL-7245) and rows of the progress meter (BL-7246).
- Gates: `Curl.Core.UnitLibrary`, `Curl.Console`, `Curl.Original.Protocol.Http.UnitLibrary` and `Curl.Protocol.Abstractions.UnitLibrary` 0 failing members.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: a550a715 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51458264845 passed
