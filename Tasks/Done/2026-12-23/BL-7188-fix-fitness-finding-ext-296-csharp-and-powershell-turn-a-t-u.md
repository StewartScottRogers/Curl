---
id: BL-7188
title: Fix fitness finding EXT-296: `--csharp` and `--powershell` turn a `-T` upload into a program that empties the remote file, with no warning
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/CodeGeneration/Curl.Extension.CodeGeneration.UnitLibrary/GeneratedRequest.cs, Extended/Features/CodeGeneration/Curl.Extension.CodeGeneration.UnitLibrary/CSharpProgram.cs, Extended/Features/CodeGeneration/Curl.Extension.CodeGeneration.UnitLibrary/PowerShellScript.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7188 — Fix fitness finding EXT-296: `--csharp` and `--powershell` turn a `-T` upload into a program that empties the remote file, with no warning

## Goal

Finding EXT-296 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-296 [Medium] (new): `--csharp` and `--powershell` turn a `-T` upload into a program that empties the remote file, with no warning

- **Severity / confidence:** Medium (data loss when the generated program is run), Confirmed on Windows with both languages.
- **Set-up:** dufs v0.47.0 (WebDAV) on P.
- **Repro:** `curl -sS -T f3k http://127.0.0.1:P/dir/keep.bin --csharp u.cs --powershell u.ps1`, then `dotnet run u.cs` or `pwsh -File u.ps1`.
- **Expected:** the code reads the file, or fails, or at least says the body is missing. ADR-1138 records that the body is left out, but the help promises "the HTTP requests of a command line", and neither curl nor the generated file mentions it.
- **Actual:** the program sends a PUT with no body. The remote file goes from 3000 to 0 bytes and the program exits 0. `-b k=v` cookies are also left out without a comment.
- **Likely source:** `GeneratedRequest.cs`, `CSharpProgram.cs`, `PowerShellScript.cs`.
- **Acceptance:** after running either program the file still has 3000 bytes.

## Acceptance criteria

- [x] EXT-296's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed in commit 5cbc52e18a (ADR-1800, ADR-1138 updated). Cause: the upload stream was never read into the generated request. A body that can be read ahead (seekable, up to 1 MiB) is now written into the program; otherwise, and for partial uploads, the program only throws and sends nothing. -b cookie strings are sent; cookie files are named in a "Left out" comment. Reproduced end to end on Windows with the built curl against a loopback server: the stored file stays 3000 bytes. Unit tests (57 passed, 1 skipped), gates and format of the touched files are clean. The solution-wide build and test were not run.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 858bd7f3 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51497353494 passed
