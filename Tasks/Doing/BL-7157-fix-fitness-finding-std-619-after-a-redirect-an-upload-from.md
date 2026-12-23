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
completed:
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

- [ ] STD-619's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: a550a715 be179a8f 06ae493a c271975f efc6e1b7.
