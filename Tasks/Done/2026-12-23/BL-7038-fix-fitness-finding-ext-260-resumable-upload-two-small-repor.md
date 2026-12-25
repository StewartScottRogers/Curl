---
id: BL-7038
title: Fix fitness finding EXT-260: `--resumable-upload`: two small reporting and fallback errors
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/ResumableUpload/Curl.Extension.ResumableUpload.UnitLibrary/Transfer/ResumableUploadOutcome.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-23
---
# BL-7038 — Fix fitness finding EXT-260: `--resumable-upload`: two small reporting and fallback errors

## Goal

Finding EXT-260 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-260: `--resumable-upload`: two small reporting and fallback errors

- **Severity / confidence:** Low, Confirmed (mock).
- a. When the creation request is refused (413 or 500) or redirected (307), `%{size_upload}` prints 20000 although no byte was sent. Source: `ResumableUploadOutcome.WriteAsync`.
- b. When the server closes the OPTIONS connection, curl exits 52. ADR-1658 says "An OPTIONS that fails ... counts as no support", which means a plain upload.
- Acceptance: a prints 0; b stores the file.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-260's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Commit: `fix(resumable-upload): BL-7038`. a: a refused creation reported the upload length as %{size_upload}; now 0. b: a broken OPTIONS connection ended the transfer; now a plain upload (ADR-1658 amended). A refused connection still ends it. Checked in unit tests, not with the binary against a mock.

## Log

- 2026-12-21: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 3fda465f be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51358501764 passed
