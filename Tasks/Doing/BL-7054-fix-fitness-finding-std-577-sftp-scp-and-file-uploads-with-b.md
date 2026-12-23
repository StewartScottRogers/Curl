---
id: BL-7054
title: Fix fitness finding STD-577: SFTP, SCP and file uploads with -B, and their counters
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/File/Curl.Original.Protocol.File.UnitLibrary/FileProtocolHandler.cs, Original/Protocols/File/Curl.Original.Protocol.File.UnitLibrary/CrlfUploadConverter.cs]
requirement: none
created: 2026-12-21
completed:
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

- [ ] STD-577's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 76831ca4 be179a8f 06ae493a c271975f efc6e1b7.
