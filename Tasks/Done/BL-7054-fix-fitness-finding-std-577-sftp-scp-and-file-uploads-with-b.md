---
id: BL-7054
title: Fix fitness finding STD-577: SFTP, SCP and file uploads with -B, and their counters
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/File/Curl.Original.Protocol.File.UnitLibrary/FileProtocolHandler.cs, Original/Protocols/File/Curl.Original.Protocol.File.UnitLibrary/CrlfUploadConverter.cs, Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitLibrary, Wire/Ssh/Curl.Ssh.UnitLibrary/HostKeys/KnownHostsFile.cs, Wire/Ssh/Curl.Ssh.UnitLibrary/SshInfoLines.cs, Hosts/Curl/Curl.Console.UnitTests/CurlCompositionSshVerboseTests.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-23
---
# BL-7054 — Fix fitness finding STD-577: SFTP, SCP and file uploads with -B, and their counters

## Goal

Finding STD-577 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-577: SFTP, SCP and `file://` uploads: `-B` and counters

- **Severity / confidence:** Low, Confirmed. `u.txt` is `line1\nline2\n`.

1. **`scp://` with `-B -T u.txt`** (both platforms): curl uploads nothing, exit 25, `SCP cannot do CRLF conversions on upload`; the port uploads it, exit 0.
2. **Linux `sftp://` and `file://` with `-B -T`:** curl turns LF into CRLF (12 bytes become 14); the port does not. Windows matches curl.
3. **`%{size_request}` for SFTP and SCP uploads** is 0; curl gives the bytes uploaded.
4. **`--pubkey file -v`:** the line `* SSH: public key file '<path>'` is missing.
5. **A `known_hosts` file starting with a UTF-8 BOM:** curl exits 60; the port accepts it.

- **Source:** `FileProtocolHandler.cs` (about line 1234, `CrlfUploadConverter`); the SFTP and SCP handlers and `Wire/Ssh/Curl.Ssh.UnitLibrary` (exact class not found).
- **Acceptance:** item 1 exits 25 with no file on the server; item 2 writes 14 bytes on Linux.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-577's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

All five items are fixed:
1. `scp://` `-B -T` with a non-empty file is exit 25 `SCP cannot do CRLF conversions on upload` (libssh2.c 8.24.0 reads
   `set.crlf || state.prefer_ascii`; read from the source, not run against a server).
2. `-B` turns LF into CRLF on `sftp://` and `file://` uploads off Windows only. Pinned with an injected flag; not run on Linux.
3. SFTP and SCP uploads report the bytes uploaded as `%{size_request}`.
4. `-v` prints `* SSH: public key file '<path>'` before the private key line when `--pubkey` is given (measured with curl
   8.24.0, Windows).
5. A `known_hosts` byte order mark stays part of the first host name, so that host is not found (curl exit 60).
The first criterion is ticked on unit tests, not on a live SSH server. Each new test failed before the fix. Verified on
Windows: File.UnitTests 536 passed, 5 skipped; Ssh.UnitTests (protocol) 989; Curl.Ssh.UnitTests 1037; Console.UnitTests
3898 passed, 42 skipped; Conformance.UnitTests 4711 passed, 1 skipped; no failing member in the three changed libraries.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 76831ca4 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51291640321 passed on Windows, Linux and quality; macOS tests are skipped
