---
id: BL-7023
title: Fix fitness finding EXT-241: The IETF resumable upload ignores the server's `Upload-Limit: max-append-size`
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/ResumableUpload/Curl.Extension.ResumableUpload.UnitLibrary, Extended/Features/ResumableUpload/Curl.Extension.ResumableUpload.UnitTests, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7023 — Fix fitness finding EXT-241: The IETF resumable upload ignores the server's `Upload-Limit: max-append-size`

## Goal

Finding EXT-241 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-241: The IETF resumable upload ignores the server's `Upload-Limit: max-append-size`

- **Severity / confidence:** Medium, Confirmed (mock).
- Repro: a draft server whose OPTIONS states `Upload-Limit: max-append-size=1000`; upload 3000 bytes.
- Expected: appends of at most 1000 bytes. The draft says a client must not send larger ones.
- Actual: one 3000-byte PATCH, answered 413; exit 0, nothing stored.
- Source: `ResumableUploadTransferHook.OffersIetfDraft` parses the limit and drops it.
- Acceptance: three appends, 3000 bytes stored.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-241's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Reproduced: the hook parsed `Upload-Limit` and dropped `max-append-size`. The appends are now held to the last
stated limit, only the last saying `Upload-Complete: ?1` (ADR-1742). Commit `fix(resumable-upload): BL-7023`.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 8a8d8270 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
