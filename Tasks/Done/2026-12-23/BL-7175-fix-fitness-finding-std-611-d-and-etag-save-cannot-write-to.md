---
id: BL-7175
title: Fix fitness finding STD-611: `-D` and `--etag-save` cannot write to a hidden file
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.EtagFiles.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.HeaderOutput.cs, Hosts/Curl/Curl.Console/Internals.md, Hosts/Curl/Curl.Console.UnitTests]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7175 — Fix fitness finding STD-611: `-D` and `--etag-save` cannot write to a hidden file

## Goal

Finding STD-611 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-611 [Medium] (new): `-D` and `--etag-save` cannot write to a hidden file

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- **Severity:** Medium. **Confidence:** Confirmed, repeated. **Area:** output files. **Platform:** Windows.
- **Set-up:** `/e` answers 200 with `ETag: "n"`.
- **Repro:** `echo old> h & attrib +h h & curl -sS -D h U/e` and `curl -sS --etag-save h U/e`
- **Expected:** exit 0. Headers are added to `h`, and the ETag replaces its content.
- **Actual:** `-D`: `curl: Failed to open h`, then `curl: (23) Failed writing received data to disk/application`; exit 23 and no request sent. `--etag-save`: `curl: Failed writing etag`, exit 23, old ETag kept.
- **Notes:** `-o` on a hidden file fails in both tools. `-c` and `--stderr` work in both.
- **Likely source:** the open modes in `PhysicalFileSystem.cs`. Not confirmed.
- **Acceptance:** both commands exit 0 and update the file.

## Acceptance criteria

- [x] STD-611's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Fixed by session lane 5, commit `fix(console): BL-7175 write -D and --etag-save to a file that cannot be truncated`.
- Cause: both opened the file truncating, which Windows refuses for a hidden file. The open modes in
  `PhysicalFileSystem` (the finding's guess) are right: `-o` must still fail there. `-D` now falls back to appending,
  and `--etag-save` to appending and emptying.
- Measured against curl 8.24.0 (official Windows build) with `-D`, `--etag-save`, `-o`, `-c`, `--stderr`, `--trace`,
  `--trace-ascii`, `--libcurl`, `-w %output{}` (both forms) on a hidden file and `-D` on a read-only one: the built
  Debug curl.exe leaves the same file content and exit code in every case. No ADR: measured behaviour.
- Tests: 3938 Curl.Console and 4712 conformance tests pass; `Curl.Console` 0 failing members. Linux and macOS were
  not run end to end (the finding is Windows only).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: de7ec40c be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51497353494 passed
