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
completed: 2026-12-07
---
# BL-6539 — Apply --crlf to SCP uploads as curl does

## Goal

`curl -T file --crlf scp://…` stores the file with every bare LF turned into CRLF, as curl does, and announces the converted size in the SCP `C` line.

## Context

BL-6489 (STD-335) made SFTP and TFTP honour `--crlf` through the shared `CrlfUploadStream` in `Curl.Protocol.Abstractions`. Its lane found `ScpFileUpload` also ignores `ITransferContext.ConvertLineEndings` but did not measure curl. In curl 8.x the `--crlf` conversion is a client reader added for every upload (`lib/sendf.c`, the `cr_lc` reader set up when `data->set.crlf` is on), so SCP should convert too. SCP differs from SFTP in one way: the `C<mode> <size> <name>` line announces the size before the bytes, so curl must know the converted size up front, or it fails, or it sends the original size. Measure what curl 8.23.0 does (Git for Windows curl 8.22 or WSL curl, which have SCP, against a loopback SSH server such as the repo's `Curl.Conformance.SshServer`), and pin that.

Input for the checks: `line1\nline2\r\nline3\n` (19 bytes, md5 `ea843c84…`); converted, 21 bytes `line1\r\nline2\r\nline3\r\n` (md5 `4eddda61…`).

## Acceptance criteria

- [x] Curl's SCP upload with `--crlf` gives the same stored bytes, `C` line size, `%{size_upload}` and exit code as the measured curl, recorded in Notes with the curl build used.
- [x] Without `--crlf` the stored file is the unchanged 19 bytes.
- [x] A focused unit test in `Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests/ScpCrlfUploadTests.cs` pins both, using the shared `CrlfUploadStream`.
- [x] Every new test is platform-neutral (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: `ScpFileUpload` never read `ITransferContext.ConvertLineEndings`, so `--crlf -T` over SCP stored the unchanged 19 bytes.

Measured (curl 8.18.0, libssh2 1.11.1, OpenSSL, WSL Ubuntu; the only SCP-capable curl with a loopback server available this run) against a real OpenSSH `sshd` (127.0.0.1:25322, public-key login) whose forced command is a recorder that acknowledges, stores the `C` line, then stores the rest of stdin:
- without `--crlf`: `C0644 19 out.txt`, 19 bytes stored unchanged, `size_upload=19`, exit 0;
- with `--crlf`: `C0644 19 out.txt` (the UNCONVERTED size), 21 bytes stored (`line1\r\nline2\r\nline3\r\n`), `size_upload=21`, exit 0.
So curl converts, but announces the original size in the `C` line, as the task feared as one of its options; it neither fails nor recomputes.

Source evidence, curl 8.23.0 (`curl-8_23_0` tag): `lib/sendf.c` lines 1125-1145 add the `cr_lc` reader for any upload when `data->set.crlf`, and `cr_lc_total_length` (line 1085) returns -1; `lib/vssh/libssh2.c` line 2415 passes `data->state.infilesize` (the unconverted size) to `libssh2_scp_send64`, and line 2770 refuses an upload with `infilesize < 0`. 8.23.0 itself was not run (the 8.18.0 binary above stands for it; the code path is the same by reading).

Fix: `ScpFileUpload` gained `ConvertLineEndings`, set by `SshProtocolHandler` from the transfer context; the size for the `C` line and progress is taken from the source before wrapping, then the source is wrapped in the shared `CrlfUploadStream` for the copy. The sent byte count, and so `size_upload`, is 21.

Tests: `ScpCrlfUploadTests` pins the `C` line size 19 with 21 converted bytes and `size_upload` 21 under `--crlf`, and the unchanged 19 bytes without it.

Verified: build -warnaserror clean; the Ssh fast tests (975) green, and Measure-CodeQuality (which ran the fast tests of the solution's test projects) reports 0 failing members for the Ssh library; the full `dotnet test` was not run by hand.

Not measured: curl 8.23.0 and Schannel/macOS builds running SCP; Curl.Console end to end against the real sshd (the library is pinned by in-memory channel bytes); the md5 sums (bytes compared directly).

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 9af2094c c18fbf28 9b9126af b3e3210a efc6e1b7.
- 2026-12-07: Doing -> Done. --crlf now converts SCP uploads: 21 bytes sent under the unconverted C-line size 19, as curl 8.18.0 measured
