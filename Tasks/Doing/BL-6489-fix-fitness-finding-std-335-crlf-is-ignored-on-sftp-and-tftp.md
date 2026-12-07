---
id: BL-6489
title: Fix fitness finding STD-335: `--crlf` is ignored on SFTP and TFTP uploads, so the stored file is wrong and the exit code is 0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitLibrary/Sftp/SftpFileUpload.cs, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpUpload.cs, Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests/FitnessStd335Tests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6489 — Fix fitness finding STD-335: `--crlf` is ignored on SFTP and TFTP uploads, so the stored file is wrong and the exit code is 0

## Goal

STD-335 from the outside fitness review of 2026-12-07T0124 no longer reproduces: `--crlf` is ignored on SFTP and TFTP uploads, so the stored file is wrong and the exit code is 0. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-335`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows and Linux, several runs each) · **Area:** SFTP and TFTP upload · **Flag:** silent wrong data with exit 0
- **Setup:** `<work>/crlf.txt` holds `line1\nline2\r\nline3\n` (19 bytes, md5 `ea843c84…`). SFTP: `curlreview/asyncssh:1` with user `test`, password `test`, writable `/upload`, on `127.0.0.1:25300`. TFTP: any TFTP server that accepts WRQ, on `127.0.0.1:25500`.
- **Repro:**
  - `curl-ref -k -u test:test --crlf -T <work>/crlf.txt sftp://127.0.0.1:25300/upload/r.txt` and `curl-port -k -u test:test --crlf -T <work>/crlf.txt sftp://127.0.0.1:25300/upload/p.txt`, then download both and compare.
  - `curl-ref --crlf -T <work>/crlf.txt tftp://127.0.0.1:25500/r.txt` and `curl-port --crlf -T <work>/crlf.txt tftp://127.0.0.1:25500/p.txt`, then compare the stored files.
- **Expected:** every LF not already preceded by CR becomes CRLF: the stored file is 21 bytes, `line1\r\nline2\r\nline3\r\n`, md5 `4eddda61…`, exit 0. SFTP references: Git for Windows curl 8.22, WSL curl 8.18, curl 8.23.0 in byo-curl. TFTP references: System32 curl 8.23.0 and WSL curl 8.18.
- **Actual:** exit 0, but the stored file is the unchanged 19-byte input, on Windows and Linux. The port's FTP, FILE, HTTP, SMTP and IMAP uploads apply `--crlf` correctly (FTP STOR stores 21 bytes, md5 `4eddda61…`).
- **Likely location:** `Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitLibrary/Sftp/SftpFileUpload.cs` and `Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpUpload.cs` never read `ITransferContext.ConvertLineEndings`; the other protocols wrap the source stream (`CrlfUploadConverter.cs` in Ftp and File, `HttpCrlfUploadStream.cs` in Http).
- **Acceptance check:** the port's stored file is 21 bytes with md5 `4eddda61…`, byte-identical to curl-ref's, on Windows and Linux; without `--crlf` it is still 19 bytes with md5 `ea843c84…`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] the port's stored file is 21 bytes with md5 `4eddda61…`, byte-identical to curl-ref's, on Windows and Linux; without `--crlf` it is still 19 bytes with md5 `ea843c84…`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitTests/FitnessStd335Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: c281e624 4fd4df67 06ae493a efc6e1b7.
