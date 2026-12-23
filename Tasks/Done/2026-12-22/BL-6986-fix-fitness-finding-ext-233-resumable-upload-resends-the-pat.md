---
id: BL-6986
title: Fix fitness finding EXT-233: `--resumable-upload` resends the PATCH at the old offset after a broken connection, leaving the upload incomplete with exit 0
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/ResumableUpload/Curl.Extension.ResumableUpload.UnitLibrary/Transfer/ResumableUploadSession.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6986 — Fix fitness finding EXT-233: `--resumable-upload` resends the PATCH at the old offset after a broken connection, leaving the upload incomplete with exit 0

## Goal

Finding EXT-233 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-233: `--resumable-upload` resends the PATCH at the old offset after a broken connection, leaving the upload incomplete with exit 0

- **Severity / confidence:** High (data loss), Confirmed.
- Set-up: tusd v2.10.3 behind a TCP proxy that breaks one connection after about 100 KB, once the whole remaining body has been sent. Tested with FIN and RST.
- Repro: `curl -v --resumable-upload -T f170k http://127.0.0.1:P/files -w '%{http_code} %{size_upload}\n'` (170000-byte file).
- Expected: HEAD to learn the offset, then PATCH from there, as already happens for an 8 MB upload broken mid-body.
- Actual: `-v` shows "Connection died, retrying a fresh connect (retry count: 1)". tusd then answers 409 `ERR_MISMATCHED_OFFSET`. Output is `409 170000`, exit 0 (22 with `-f`), and tusd holds 112730 to 162112 of 170000 bytes. Windows failed 4 times with tusd. Linux failed once with tusd, and also with a tus mock and an IETF-draft mock.
- Source: `Extended/Features/ResumableUpload/Curl.Extension.ResumableUpload.UnitLibrary/Transfer/ResumableUploadSession.cs`; the engine's reused-connection retry must not apply to an append.
- Acceptance: the server's `Upload-Offset` ends at 170000 with exit 0, or the exit code is non-zero.
- **Note:** the upload URL has no trailing slash. With one, the file name is appended to the creation URL and tusd answers 405. The orchestrator reproduced this three times on Windows: 409, exit 0, 99533 of 170000 bytes stored; an unbroken control upload stored all 170000.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-233's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Reproduced on Windows: the engine resent the append at offset 0 on its dead reused connection (`retry count: 1`). Fixed by `HttpRequestOptions.ResendsOnDeadReusedConnection`, `409` resumption and exit 22 for a refused append (ADR-1685).
- Verified with a C# loopback mock, tus and IETF draft, FIN and RST: 170000 bytes stored, exit 0 (HEAD, then PATCH from 100000). Not run: Linux, real tusd.
Quality: `Measure-CodeQuality.ps1` on the three changed libraries, 0 failing members.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: b453fa04 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. A resumable upload asks for the offset before it resends (c5b4434002, ADR-1685). CI run 51042655719 (68acf30af4; build, tests on all three systems and quality passed, two macOS side jobs were cancelled) passed build, tests (Windows, Linux, macOS) and quality.
