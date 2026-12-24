---
id: BL-7189
title: Fix fitness finding EXT-297: `--http-file` resolves a `< ./file` body against the current folder, not the `.http` file's folder
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpFile/Curl.Extension.HttpFile.UnitLibrary/HttpFileRequest.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7189 — Fix fitness finding EXT-297: `--http-file` resolves a `< ./file` body against the current folder, not the `.http` file's folder

## Goal

Finding EXT-297 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-297 [Medium] (new): `--http-file` resolves a `< ./file` body against the current folder, not the `.http` file's folder

- **Severity / confidence:** Medium, Confirmed on Windows.
- **Repro:** `hf/p.http` holds `PUT http://127.0.0.1:P/echo`, a blank line and `< ./b.txt`. From a folder with another `b.txt` holding `WRONG`: `curl -sS --http-file ../hf/p.http`
- **Expected:** `hf/b.txt`. The REST Client README, which ADR-1073 follows, says the path is "relative to workspace root or current http file". The port already finds `http-client.env.json` beside the `.http` file.
- **Actual:** `WRONG` is sent, exit 0. With no such file in the current folder, exit 26.
- **Likely source:** `HttpFileRequest.cs` line 57, `["--data-binary", "@" + BodyFile]`.
- **Acceptance:** the content of `hf/b.txt` is sent from any current folder.

## Acceptance criteria

- [x] EXT-297's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Done in the commit "fix(http-file): BL-7189" (ADR-1881). Cause: a relative `<` (and `<@`) path was passed on as written, so it was read from the current folder. Both now start at the .http file's folder.

Checked on Windows on 2026-12-23 with the built curl (dotnet run) against a loopback listener: hf/b.txt was sent from another folder holding its own b.txt, from hf itself and from the folder above. One of the first three runs ended with curl exit 28 and no accepted connection in the throwaway listener; two repeats of that case passed.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 80f35f51 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
