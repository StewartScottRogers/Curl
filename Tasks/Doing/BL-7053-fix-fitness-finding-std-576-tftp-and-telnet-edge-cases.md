---
id: BL-7053
title: Fix fitness finding STD-576: TFTP and TELNET edge cases
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpProtocolHandler.cs, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpUnexpectedOpcode.cs, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary/TftpOptionAcknowledgement.cs, Original/Protocols/Telnet/Curl.Original.Protocol.Telnet.UnitLibrary/TelnetProtocolHandler.cs, Original/Protocols/Telnet/Curl.Original.Protocol.Telnet.UnitLibrary/TelnetOutbox.cs]
requirement: none
created: 2026-12-21
completed:
---
# BL-7053 — Fix fitness finding STD-576: TFTP and TELNET edge cases

## Goal

Finding STD-576 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-576: TFTP and TELNET edge cases

- **Severity / confidence:** Low, Confirmed. **Platform:** Windows and Linux unless stated.

1. **TFTP ACK to a read request** (`00 04 00 00`): curl exits 71, `TFTP: Illegal operation`; the port starts sending DATA and ends with exit 28.
2. **TFTP `--crlf -T` with a 4-byte file:** curl sends `tsize 4`; the port sends `tsize 0`.
3. **TFTP counters and `-v`:** `%{size_download}` is 0, not 512, when an error follows a full block. Lines such as `Internal error: Unexpected packet` are missing.
4. **TELNET `-y 1 -Y 10`:** the port stops after 1 s, `Operation too slow`; curl runs until `-m` and says `Timeout was reached`.
5. **TELNET, Windows, server reset after data:** curl exits 0; the port exits 56.
6. **TELNET `%{size_request}`** leaves out doubled 0xFF bytes and is 0 on failed transfers.

- **Source:** `TftpProtocolHandler.cs`, `TftpUnexpectedOpcode.cs`, `TftpOptionAcknowledgement.cs`, `TelnetProtocolHandler.cs`, `TelnetOutbox.cs`.
- **Acceptance:** each case gives curl's exit code, bytes and counters.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [ ] STD-576's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 7e073a80 be179a8f 06ae493a c271975f efc6e1b7.
