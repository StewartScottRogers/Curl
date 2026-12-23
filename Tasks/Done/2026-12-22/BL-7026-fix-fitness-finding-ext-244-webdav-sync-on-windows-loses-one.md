---
id: BL-7026
title: Fix fitness finding EXT-244: `--webdav-sync` on Windows loses one of two members whose names differ only by case
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/WebDavTools/Curl.Extension.WebDavTools.UnitLibrary/Sync/WebDavSyncPlanner.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7026 — Fix fitness finding EXT-244: `--webdav-sync` on Windows loses one of two members whose names differ only by case

## Goal

Finding EXT-244 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-244: `--webdav-sync` on Windows loses one of two members whose names differ only by case

- **Severity / confidence:** Medium (silent loss in the local copy), Confirmed, Windows only.
- Server: dufs with `A.txt` = `UPPER` and `a.txt` = `lower`.
- Repro: `curl --webdav-sync sy http://127.0.0.1:P/dir/`, run twice.
- Expected: both contents kept, or an error naming the collision.
- Actual: both are reported `downloaded`, exit 0, but one file exists, holding `UPPER`. The second run reports both `current`. Linux keeps both.
- Source: `Extended/Features/WebDavTools/.../Sync/WebDavSyncPlanner.cs`.
- Acceptance: non-zero exit and a message naming the two members, or two files.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-244's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed in a567d8bf1a (ADR-1746). Cause: two members differing only by case were planned as two downloads to one local file. Where the file system ignores case (every platform but Linux) the sync now ends with exit 23 naming both before downloading anything in that collection. WebDavTools unit tests 144 passed, Conformance.Extended 1749 passed and 1 skipped; library inside the four gates. Not run against a real dufs server.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 711f280c be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
