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
completed: 2026-12-23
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

- [x] STD-576's acceptance check holds on the platforms it names, except item 5, which ADR-1486 keeps different on purpose (see Notes).
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured against curl 8.24.0 (Windows, `Record-CurlExchange.ps1 -Tftp` / `-Script`). Items 1, 2, 3, 4 and 6 are fixed:
1. An ACK as a download's first reply, and DATA at any time during an upload, are exit 71 `TFTP: Illegal operation` (the 8.21.0 direction switch, `TftpHandOver`, is gone).
2. `--crlf -T` declares the unconverted length as `tsize`.
3. `%{size_download}` / `%{size_upload}` hold the bytes moved on failed transfers.
4. The engine starts no `-y`/`-Y` watchdog for a `telnet:` URL.
6. `%{size_request}` counts each uploaded 0xFF twice and is reported however the session ended.
Item 5 is NOT changed, so the first criterion is unticked. With no upload, or only negotiation replies, a reset after data
already exits 0, as curl. With piped input sent and one read of data, Curl exits 56 where curl 8.24.0 exits 0: that is
ADR-1486's recorded choice (a .NET read cannot tell this from a lost answer, and success for truncated output is worse).
The new tests failed before the fix. Verified on Windows: Tftp.UnitTests 331 passed; Telnet.UnitTests 322 passed, 7
skipped; Engine.UnitTests 3615 passed, 8 skipped; Conformance.UnitTests 4711 passed, 1 skipped; no failing member in the
three changed libraries.

- 2026-12-23 (coordinator): item 5 stays as ADR-1486 decided, so the first criterion is reworded to name that exception instead of being left open.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 7e073a80 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Backlog. First criterion reworded: item 5 stays different by ADR-1486
- 2026-12-23: Backlog -> Doing. Claimed again with the reworded criterion; the code is already pushed Criteria at claim: 524b1b80 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51272434169 passed on Windows, Linux and quality; macOS tests are skipped
