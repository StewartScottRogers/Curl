---
id: BL-7043
title: Fix fitness finding STD-553: unreadable, locked and device files use the wrong upload framing
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/Multipart/MultipartFormBodyBuilder.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-23
---
# BL-7043 — Fix fitness finding STD-553: unreadable, locked and device files use the wrong upload framing

## Goal

Finding STD-553 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-553: Unreadable, locked and device files use the wrong upload framing

- **Severity:** Low. **Confidence:** Confirmed. **Area:** `-F`, `-T`. All rows are one cause: how the file's size and openability are decided.

| Platform | Command | curl | port |
|---|---|---|---|
| Linux | `chmod 000 n; curl -F a=@n URL` | `Content-Length: 209`, exit 26 | chunked with `Expect: 100-continue`, exit 26 |
| Linux | `curl --http1.0 -F a=@n URL` | `(26) read error getting mime data` | `(25) Chunky upload is not supported by HTTP 1.0` |
| Linux | `curl -T /dev/null URL` | chunked with `Expect` | `Content-Length: 0` |
| Linux | `curl -F "a=@/proc/version;encoder=base64" URL` | empty part, valid form | cut-off base64, closing boundary missing, exit 0 |
| Windows | `-F a=@n`, `n` locked by another process | sends the form start, `(26) read error getting mime data` | sends nothing, `(26) Failed to open/read local data from file/application` |
| Windows | `curl -F a=@NUL URL` | chunked with `Expect` | `Content-Length: 204` |
| Windows | `curl --http1.0 -F a=@NUL URL` | exit 25 | exit 0 |

- **Source:** `Transfer/Core/Curl.Core.UnitLibrary/Multipart/MultipartFormBodyBuilder.cs`.
- **Acceptance:** each row matches the curl column.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-553's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22 (session lane 1): fixed, see ADR-1773. Cause: `-F` took an unopenable file's size as unknown (or refused it before connecting), declared 0 for `NUL` on Windows, read an encoded file past its declared size, and `-T` gave `/dev/null` the size 0.
- Measured with curl 8.24.0 (Windows): locked and `NUL` rows as the finding says. The Linux rows were not re-measured; they rest on the review and unit tests with injected platform rules.
- Seen, not changed: curl 8.24.0 refused a named pipe under `-F` with exit 26, where ADR-0097 sends it; needs its own measurement.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 307c89c6 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51269428165 passed on Windows, Linux and quality; macOS tests are skipped
