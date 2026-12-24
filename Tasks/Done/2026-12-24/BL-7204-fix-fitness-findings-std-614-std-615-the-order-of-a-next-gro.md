---
id: BL-7204
title: Fix fitness findings STD-614, STD-615: the order of a --next group without a URL, and -F f=@- with several URLs
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.cs, Transfer/Core/Curl.Core.UnitLibrary/Multipart/MultipartFormBodyBuilder.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7204 — Fix fitness findings STD-614, STD-615: the order of a --next group without a URL, and -F f=@- with several URLs

## Goal

Findings STD-614, STD-615 from the outside fitness review of 2026-12-23T0615 no longer reproduce: Curl behaves as their acceptance checks state. They are one task because they are small and in the same area.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### STD-614 [Low] (new): A `--next` group without a URL is handled in the wrong order

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- **Severity:** Low. **Confidence:** Confirmed. **Area:** `--next`, `-Z`, `--fail-early`. **Platforms:** Windows, Linux.
- **Repro 1:** `curl -sS -Z U/a --next -A x`
- **Expected 1:** no request; `curl: (2) no URL specified`, the "try" line, `curl: (2) Failed initialization`; exit 2.
- **Actual 1:** `U/a` is fetched and printed, then exit 2.
- **Repro 2:** `curl -sS --fail-early http://127.0.0.1:1/ --next -A x`
- **Expected 2:** exit 7.
- **Actual 2:** exit 2, with an extra `no URL specified`.
- **Likely source:** `Hosts/Curl/Curl.Console/CurlCommandRunner.NoUrlTransfers.cs`.
- **Acceptance:** exit codes and requests as expected.

### STD-615 [Low] (new): `-F f=@-` with several URLs fails before the second connection

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- **Severity:** Low. **Confidence:** Confirmed. **Area:** `-F`. **Platforms:** Windows, Linux.
- **Repro:** `printf abc | curl -sS -F f=@- U/a http://127.0.0.1:1/`
- **Expected:** exit 7, connection refused.
- **Actual:** `curl: (26) client mime read EOF fail, only 162/165 of needed bytes read`, exit 26. With a reachable second URL both exit 26, but curl sends the request head first and says `read error getting mime data`.
- **Likely source:** `Transfer/Core/Curl.Core.UnitLibrary/Multipart/MultipartFormBodyBuilder.cs`. Not confirmed.
- **Acceptance:** the repro exits 7.

## Acceptance criteria

- [x] STD-614's acceptance check holds on the platforms it names.
- [x] STD-615's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-24 (session lane 7): fixed on `work/dark-factory` in the `fix(console): BL-7204` commit, ADR-1901.
  STD-614: under `-Z` a refused later group leaves the earlier transfers unperformed and failing with exit 2, and a
  run stopped by a failure says nothing about the later group. STD-615: a later `@-` transfer connects, sends the
  form up to the input and fails with `read error getting mime data`. Compared with curl 8.24.0 on Windows through
  `Record-CurlExchange.ps1`; Linux was checked by unit tests only, not against a Linux curl.
- The change is wider than `touches`: new `CurlCommandRunner.RefusedNextGroup.cs`, `.Form.cs`, `.OptionGroups.cs`,
  `RunningTransferState.cs` and `MultipartBodySegments.cs`, `MultipartFormBuildResult.cs`.
- Not done: a `-d` with `-I` conflict in a later group under `-Z` still starts the earlier transfers (ADR-1901).
- 2026-12-24 (session lane 7, BL-7321): the comparison with curl 8.24.0 was repeated with the final build (native AOT,
  Windows, after the last `%{conn_id}` change). The no-URL, `-F` with `-d`, `--fail-early` and two `-F f=@-` cases match
  in exit code, requests, stdout (`%{exitcode} %{urlnum} %{xfer_id} %{conn_id}`) and stderr, ignoring only the elapsed
  milliseconds and the multipart boundary. The repeat first found one difference: a refused group wrote the `-w` line
  feed as CR LF where curl wrote LF. BL-7321 fixed that; the `-d` with `-I` case is fixed there too.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: a88bb9f3 707bc9dc be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-24: Doing -> Done. CI run 51599527028 passed
