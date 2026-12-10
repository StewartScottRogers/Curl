---
id: BL-6605
title: Fix Surly bug: Curl.Api throws "SCP requires a known file size for upload" on every scp upload
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Api/Curl.Api, Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Context.cs, Transfer/Engine/Curl.Engine.UnitTests/ManagedEasyTransferTests.InFileSize.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6605 — Fix Surly bug: Curl.Api throws "SCP requires a known file size for upload" on every scp upload

## Goal

`CurlClient.SendAsync` uploads an `scp://` request whose body is a `byte[]` or a `Stream` of known length, as `curl -T` does.

## Context

Surly bug report `Z:\repos\Surly\Documentation\Bug-Reports\2026-12-09T1223-Curl-bug-report.md` (Surly commit e4856eca), re-run 2026-12-09 against Curl v0.4.0-preview.15 (84fd97cf7d), win-x64, with Surl v0.1.18 as the server; reference C curl 8.18.0 (libssh2 1.11.1) and OpenSSH 10.5p1.

Finding 2 (High). Repro: the Surly recipe `Book/parts/03-secure-servers/chapters/03-serving-over-ssh/recipes/scp-copy-a-file-both-ways-in-csharp/` (in Z:\repos\Surly): `new CurlRequest(HttpMethod.Put, new Uri($"scp://127.0.0.1:{port}/deploy.txt")) { Authentication = ..., Ssh = new CurlSshOptions { HostPublicKeySha256 = pin } } with { Body = Encoding.UTF8.GetBytes("release 42") }`, then `await client.SendAsync(request, ...)`. Observed: `CurlException: SCP requires a known file size for upload` at `CurlException.ThrowIfFailed` from `TransferCancellation.ThrowIfFailed`; the same with a Stream body of known length and with HttpMethod.Post. Expected: uploaded; Curl.Api knows the body length and should pass it as the upload size (libcurl's CURLOPT_INFILESIZE_LARGE) for SCP. Downloads work, and `curl -T` uploads work. Find where Curl.Api maps a body to the transfer options and pass the known length; a seekable Stream gives Length; a body with no known length still gets curl's error.

Once fixed on `master` with CI green, the interactive session tags the next `v0.4.0-preview.N` and messages the `surly-*` session (CLAUDE.md standing rule).

## Acceptance criteria

- [x] Curl.Api uploads an `scp://` request with a `byte[]` body and with a seekable `Stream` body; a unit test pins each through the SCP path with a fake connection.
- [x] A body with no known length still fails with `SCP requires a known file size for upload`.
- [x] The Libcurl host's CURLOPT_INFILESIZE_LARGE path is checked for the same bug and fixed too if it has it.
- [x] `dotnet build -warnaserror` is clean and the affected `.UnitTests` projects are green; the four quality gates hold.

## Notes

Root cause: Curl.Api already sets InFileSize; the engine (ManagedEasyTransfer.DeclaredLengthSchemes) held a read-callback upload to it only for http, https, smb, smbs, imap and imaps, so an scp upload reached the SSH handler with no length. scp is now in the set; Libcurl shares the same engine path, so CURLOPT_INFILESIZE_LARGE is fixed too. Pinned by DeclaredUploadLengthOf rows in ManagedEasyTransferTests.InFileSize.cs; the no-length failure stays pinned by ScpFileUploadTests and SshProtocolHandlerTests.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 6169440f 2517034d 3a512695 15b77c90.
- 2026-12-09: Doing -> Done. scp added to the engine's declared-length upload schemes
