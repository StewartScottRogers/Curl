---
id: BL-6977
title: Fix fitness finding STD-521: Saving cookies, HSTS or alt-svc empties the existing file when it cannot be replaced
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/FileSystem/PhysicalFileSystem.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6977 — Fix fitness finding STD-521: Saving cookies, HSTS or alt-svc empties the existing file when it cannot be replaced

## Goal

Finding STD-521 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-521: Saving cookies, HSTS or alt-svc empties the existing file when it cannot be replaced

- **Severity:** High. **Confidence:** Confirmed. **Area:** `-c`, `--hsts`, `--alt-svc`. **Platform:** Linux only (Windows equal, including with create denied on the folder).
- **Set-up:** HTTP server on P answering 200 with `Set-Cookie: s=1; path=/` and `Content-Length: 1`. Run as a non-root user.
- **Repro 1, folder not writable:**
  ```
  mkdir d; printf 'other.example\tFALSE\t/\tFALSE\t0\tk\tv\n' > d/jar; chmod 555 d
  curl -sS -c d/jar http://127.0.0.1:P/ -o /dev/null; wc -c d/jar
  ```
- **Repro 2, link:** `echo KEEP > real; ln -s real jar; curl -sS -c jar http://127.0.0.1:P/ -o /dev/null; cat real` (a hard link behaves the same).
- **Expected:** exit 0. In repro 1 the old jar keeps its content. In repro 2 `real` still holds `KEEP` and `jar` becomes a new regular file.
- **Actual:** exit 0, no message. In repro 1 `d/jar` is 0 bytes. In repro 2 `real` is 0 bytes. `--hsts` and `--alt-svc` do the same.
- **Cause:** the file is opened with truncation before the temporary file is made. ADR-1368 copied this from curl 8.18; 8.24.0 no longer does it.
- **Source:** `Transfer/Core/Curl.Core.UnitLibrary/FileSystem/PhysicalFileSystem.cs`, `OpenForReplace`.
- **Acceptance:** both repros keep the old content for all three options, and a normal save still works.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-521's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause confirmed: `OpenForReplace` opened the path with `FileMode.Create` before the temporary file. Now `OpenOrCreate` off Windows (ADR-1678).
- Measured `curlimages/curl:8.24.0` as uid 1234 (read-only folder, symbolic and hard links, dangling link, 0444, 0000, missing, FIFO, directory, /dev/null) and ran the fixed `curl.dll` (framework-dependent, not a native publish) beside it in `dotnet/sdk:10.0` as uid 1234: same files, modes, sizes and contents for all three options.
- `PhysicalFileSystem` tests in `Curl.Core.UnitTests` also ran on Linux as uid 1234: 71 passed, 21 Windows-only skipped.
- Windows was not changed: it never opens an existing file (ADR-1385), and the finding reports it equal.
- Quality: `Measure-CodeQuality.ps1 -Library Curl.Core.UnitLibrary`, 0 failing members. The run was stopped after about 30 of the consuming test projects (Curl.Core.UnitTests among them) for time and scored with `-SkipTestRun`; more projects could only add coverage.

## Log

- 2026-12-21: Created.
- 2026-12-21: Backlog -> Doing. Criteria at claim: f4c7124a be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. A cookie, HSTS or alt-svc file keeps its content when it cannot be replaced (85af385164, ADR-1678). CI run 50991033337 (07c415bbbf) passed build, tests (Windows, Linux, macOS) and quality.
