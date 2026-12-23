---
id: BL-7022
title: Fix fitness finding EXT-240: `--resumable-upload` treats a 2xx append that states a smaller offset as complete
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/ResumableUpload/Curl.Extension.ResumableUpload.UnitLibrary, Extended/Features/ResumableUpload/Curl.Extension.ResumableUpload.UnitTests, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7022 — Fix fitness finding EXT-240: `--resumable-upload` treats a 2xx append that states a smaller offset as complete

## Goal

Finding EXT-240 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-240: `--resumable-upload` treats a 2xx append that states a smaller offset as complete

- **Severity / confidence:** Medium, Confirmed (mock, tus and IETF draft).
- Repro: a server whose PATCH answers 204 with `Upload-Offset: 10000` for a 20000-byte body; `curl --resumable-upload -T f20k http://127.0.0.1:P/files`.
- Expected: continue from 10000, or fail.
- Actual: exit 0 with half the file stored. `Upload-Complete: ?0` is ignored in the same way.
- Source: `ResumableUploadFlow.UploadAsync` never checks the append response's offset.
- Acceptance: 20000 bytes stored, or a non-zero exit.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-240's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Reproduced: `ResumableUploadFlow` took any 2xx append as complete (7 new tests failed before the fix). Now the
rest is appended from the offset a short 2xx states while it advances, and an append that leaves the upload short
ends with exit 22 (ADR-1742). Commit `fix(resumable-upload): BL-7022`.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 4df94b3b be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
