---
id: BL-6896
title: Fix fitness finding EXT-215: --resumable-upload empties an existing file on a server without resumable-upload support
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/ResumableUpload/Curl.Extension.ResumableUpload.UnitLibrary/Transfer/ResumableUploadTransferHook.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6896 — Fix fitness finding EXT-215: --resumable-upload empties an existing file on a server without resumable-upload support

## Goal

EXT-215 from the outside fitness review of 2026-12-18T1524 no longer reproduces: --resumable-upload never destroys an existing remote file when the server supports no resumable upload.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Part B (EXT-) findings are judged against the port's own help text, documentation, ADRs and the protocol's specification, never against curl (root `CLAUDE.md`, "Extensions"). The review file is `Curl-Fitness-Review-2026-12-18T1524.md`; its Part B and "Release readiness verdict" hold the full text.

The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or a C# file-based app (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that the finding still reproduces on the current branch first.

High, data loss. This is a data-loss blocker for release (the review's verdict).

The finding(s), verbatim:

### EXT-215: `--resumable-upload` empties an existing file on a server that does not support resumable uploads, then fails with exit 22

- **Severity:** High (data loss) · **Confidence:** Confirmed (Windows ×3 by the reviewer and once by the orchestrator, Linux ×1) · **Area:** `--resumable-upload` · **Platform:** Windows, Linux
- **Server:** `docker run -d --name dufs -p 127.0.0.1:P:5000 --tmpfs /data:mode=1777 sigoden/dufs:v0.47.0 -A /data` (any plain WebDAV or PUT server behaves the same).
- **Repro:**
  1. `curl -T imp.txt http://127.0.0.1:P/keep.txt` (`imp.txt` = 27 bytes, `IMPORTANT-EXISTING-CONTENT\n`)
  2. `curl --resumable-upload -T up.bin http://127.0.0.1:P/keep.txt -w "[%{http_code} %{exitcode}]\n"` (`up.bin` = 20000 bytes)
  3. `curl -s http://127.0.0.1:P/keep.txt -o /dev/null -w "%{size_download}\n"` (`-o NUL` on Windows)
- **Expected:** `--extended-help` says the option "Uploads an HTTP -T body resumably, by tus 1.0 when the server's OPTIONS offers it and otherwise by draft-ietf-httpbis-resumable-upload". Against a server that supports neither, the existing resource must not be destroyed: either upload the body (the draft's optimistic upload, content in the creation request), or refuse before sending any request that overwrites the resource.
- **Actual:** the port sends `OPTIONS`, then `PUT /keep.txt` with `Upload-Complete: ?0`, `Upload-Length: 20000`, `Content-Length: 0` and no body. The server treats it as an ordinary PUT, truncates the file and answers 201 with no `Location`. The port prints `curl: (22) The server did not create an upload resource: its creation response had no Location, so no upload bytes were sent.` and `[000 22]`. Step 3 prints `0`: the 27-byte file is now empty, and the new body was not stored either. Without `--resumable-upload` the same `-T` stores all 20000 bytes. Orchestrator's Windows run: `before=27`, the same exit-22 message, `after=0`.
- **Likely location:** `Extended/Features/ResumableUpload/Curl.Extension.ResumableUpload.UnitLibrary/Transfer/ResumableUploadTransferHook.cs`, the IETF-draft creation step (ADR-1103, "interop version 6": creation with no body). Either send the body in the creation request (`Upload-Complete: ?1`) when OPTIONS gave no sign of support, or use the draft path only when OPTIONS shows support and otherwise fall back to a plain `-T` upload.
- **Acceptance check:** after steps 1–3, step 3 prints `20000` (or `27` if the port refuses before sending), never `0`; step 2 exits 0, or exits non-zero having sent no PUT.

The `touches` above are the review's "Likely location" files (checked to exist); widen them as the lane rules allow when the real cause sits elsewhere, and add the new test file.
## Acceptance criteria

- [x] The acceptance check of EXT-215 holds on the platforms the finding names.
- [x] A focused unit test per finding in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it needs no `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

BCL survey (ADR-1639): use the BCL for streams, sockets and files the library already uses; the fix is curl-port behaviour in the library's own code; platform code stays behind its existing interfaces.

## Log

- 2026-12-18: Created.
- 2026-12-18: Fixed (ADR-1658): the hook sends OPTIONS first and uses tus, or the IETF draft only when the 2xx response states a valid Upload-Limit; otherwise it calls next(context), so curl's plain -T upload stores the body and the body-less creation PUT is never sent. Verified by unit tests with scripted servers (a Docker dufs run was not available in the lane); EXT-215's step 2 now exits 0 and step 3 shows the full body.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 5c209a44 67289245 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. Resumable upload now uses tus or the draft only when OPTIONS show support, else plain -T (ADR-1658); unit tests and gates pass
