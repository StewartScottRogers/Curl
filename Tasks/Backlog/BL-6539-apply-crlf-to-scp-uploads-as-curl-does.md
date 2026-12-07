---
id: BL-6539
title: Apply --crlf to SCP uploads as curl does
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6489]
touches: [Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitLibrary/Scp/ScpFileUpload.cs, Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests/ScpCrlfUploadTests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6539 — Apply --crlf to SCP uploads as curl does

## Goal

`curl -T file --crlf scp://…` stores the file with every bare LF turned into CRLF, as curl does, and announces the converted size in the SCP `C` line.

## Context

BL-6489 (STD-335) made SFTP and TFTP honour `--crlf` through the shared `CrlfUploadStream` in `Curl.Protocol.Abstractions`. Its lane found `ScpFileUpload` also ignores `ITransferContext.ConvertLineEndings` but did not measure curl. In curl 8.x the `--crlf` conversion is a client reader added for every upload (`lib/sendf.c`, the `cr_lc` reader set up when `data->set.crlf` is on), so SCP should convert too. SCP differs from SFTP in one way: the `C<mode> <size> <name>` line announces the size before the bytes, so curl must know the converted size up front, or it fails, or it sends the original size. Measure what curl 8.23.0 does (Git for Windows curl 8.22 or WSL curl, which have SCP, against a loopback SSH server such as the repo's `Curl.Conformance.SshServer`), and pin that.

Input for the checks: `line1\nline2\r\nline3\n` (19 bytes, md5 `ea843c84…`); converted, 21 bytes `line1\r\nline2\r\nline3\r\n` (md5 `4eddda61…`).

## Acceptance criteria

- [ ] Curl's SCP upload with `--crlf` gives the same stored bytes, `C` line size, `%{size_upload}` and exit code as the measured curl, recorded in Notes with the curl build used.
- [ ] Without `--crlf` the stored file is the unchanged 19 bytes.
- [ ] A focused unit test in `Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests/ScpCrlfUploadTests.cs` pins both, using the shared `CrlfUploadStream`.
- [ ] Every new test is platform-neutral (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes
## Log

- 2026-12-07: Created.
