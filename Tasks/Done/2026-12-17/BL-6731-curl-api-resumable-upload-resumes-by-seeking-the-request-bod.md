---
id: BL-6731
title: Curl.Api: resumable-upload resumes by seeking the request body to the server offset instead of throwing "necessary data rewind wasn't possible"
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/CallbackReadStream.cs, Transfer/Engine/Curl.Engine.UnitLibrary/SeekingCallbackReadStream.cs, Transfer/Engine/Curl.Engine.UnitTests/CallbackReadStreamTests.cs, Extended/Features/ResumableUpload, Hosts/Api/Curl.Api.UnitTests/Composition/CurlClientResumableUploadTests.cs, Hosts/Api/Curl.Api/README.md, Hosts/Api/Curl.Api/RequestBodies/CurlContent.cs, Documentation/Planning/Decisions/ADR-1632-a-seek-callback-moves-an-upload-back-to-any-offset-so-curl-api-resumes-a-resumable-upload.md]
requirement: none
created: 2026-12-11
completed: 2026-12-11
---
# BL-6731 — Curl.Api: resumable-upload resumes by seeking the request body to the server offset instead of throwing "necessary data rewind wasn't possible"

## Goal

A resumable-upload through Curl.Api resumes after a broken connection (HEAD, then PATCH from the server's offset) as the console does, for byte[], seekable-stream and file bodies; a non-seekable body is buffered or refused up front with a clear message.

## Context

Reported by the Surly book against Curl.Api 0.4.0-preview.19 (Z:\repos\Surly\Documentation\Bug-Reports\2026-12-11T1720-Curl-bug-report.md, Surly commit cbbca5cd); the console twin verifies, so the gap is Curl.Api's. Related: ADR-1625 (ExtensionOptions), BL-6724, BL-6726. Narrow `touches` to the files changed when claiming.

The report's section, verbatim:

> ## 1. `resumable-upload`: a resumption cannot rewind the body
> 
> `ExtensionOptions = [new("resumable-upload", null)]` starts the upload. When the connection breaks after the first `PATCH` (the stand-in keeps 40 of 110 bytes), the resumption throws from `CurlClient.SendAsync` instead of sending a `HEAD` and a `PATCH` from offset 40:
> 
> ```
> System.IO.IOException: necessary data rewind wasn't possible
>    at CallbackReadStream.MoveTo
>    at set_Position
>    at Curl.Extension.ResumableUpload.Transfer.UploadRemainderStream..ctor
>    at ResumableUploadSession.SendAsync
>    at ResumableUploadFlow.ResumeAsync
> ```
> 
> The same with a `byte[]` body, `CurlContent.FromStream(MemoryStream, length)` and `CurlContent.FromStream(File.OpenRead(...))`. `CallbackReadStream`, which Curl.Api wraps every `CurlRequest.Body` in, can move back only to position 0. Repro: the book's `resumable-upload-resume-a-broken-upload` stand-in (`upload-server.py`), then
> 
> ```csharp
> #:package Surly.Curl.Api@0.4.0-preview.19
> var request = new CurlRequest(HttpMethod.Put, "http://127.0.0.1:<port>/tus/report.txt")
> {
>     Body = File.ReadAllBytes("report.txt"),
>     ExtensionOptions = [new("resumable-upload", null)],
> };
> await CurlClient.Create().SendAsync(request);
> ```
> 
> Expected: the resumption seeks the body to the server's offset (a seekable source can; a non-seekable one could be buffered or refused up front with a clear message), as the console does.

## Acceptance criteria

- [x] The goal above holds, proven by MSTest unit tests in Curl.Api.UnitTests (fakes, no network) that reproduce the report first.
- [x] Behaviour, refusals and exit codes match the console; any design choice is recorded in an ADR.
- [x] Curl.Api's XML docs and README describe the change with one example; `--ai-help` is unchanged unless a command-line option changed.
- [x] Curl.Api stays at 100% line and branch coverage, complexity <= 10.
- [x] After the fix reaches a green `master`, the next `v0.4.0-preview.N` is tagged and the surly session is told.

## Notes

- Cause: Curl.Api hands every body to the engine as a read callback plus a seek callback, wrapped in `SeekingCallbackReadStream` with the declared length; it answered `CanSeek` but moved back only to 0. The extension's `UploadRemainderStream` moves the body back to the server's offset on a resumption, so it threw `necessary data rewind wasn't possible`.
- Fix (ADR-1632): `SeekingCallbackReadStream` moves back to any offset through the seek callback (`CallbackReadStream.MoveBack`, overridden); ioctl-only and callback-only streams still move back only to 0. `RereadableUpload` copies an unread seekable `IUploadRewinder` whose rewind to the start fails (a Curl.Api non-seekable stream given a length: its seek callback answers CantSeek), as stdin is copied (ADR-1401). A body that still cannot move to the offset ends with exit 65 and its own message (`ResumableUploadSession.RemainderOf`), never an escaping IOException.
- Repro: `CurlClientResumableUploadTests` (real managed engine, real resumable-upload hook, in-process tus stand-in as the rest of the transfer): 4 of 5 failed with the reported IOException before the fix; all 5 pass after (byte[], MemoryStream, file, non-seekable with and without a length).
- Tests: Curl.Engine.UnitTests 3496 passed; Curl.Extension.ResumableUpload.UnitTests 131 passed; Curl.Api.UnitTests 1088 passed (1113 after rebasing onto BL-6732 and BL-6734); Curl.Conformance.Extended.UnitTests 1739 passed. Builds with -warnaserror clean.
- Gates (Measure-CodeQuality -Library): Curl.Api 0 failing members; Curl.Extension.ResumableUpload.UnitLibrary 0 failing; Curl.Engine.UnitLibrary first run 1 failing (CallbackReadStream.MoveBack branch 75%: ioctl stream back to 0 untested), test added, rerun 0 failing. Changed methods' complexity all <= 4.
- Console behaviour is unchanged: its file uploads are FileStreams and stdin is not seekable, neither is a seek-callback stream.

Tagged v0.4.0-preview.20 at master 702468ac14 on 2026-12-11; release run 48937235576 pushed the 16 packages to nuget.org; the surly session was told.

## Log

- 2026-12-11: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 99cb23b8 6a3d53d6 5433d2d1 a921fbe8 2f292a9f.
- 2026-12-11: Doing -> Blocked. waiting for the preview tag
- 2026-12-11: Blocked -> Doing. Criteria at claim: 99cb23b8 6a3d53d6 5433d2d1 a921fbe8 2f292a9f.
- 2026-12-11: Doing -> Done. v0.4.0-preview.20 released; surly told
