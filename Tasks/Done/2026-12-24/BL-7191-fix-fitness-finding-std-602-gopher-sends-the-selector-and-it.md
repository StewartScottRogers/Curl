---
id: BL-7191
title: Fix fitness finding STD-602: Gopher sends the selector and its CRLF far enough apart that a server reading once resets the connection
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Gopher/Curl.Original.Protocol.Gopher.UnitLibrary/GopherProtocolHandler.cs, Original/Protocols/Gopher/Curl.Original.Protocol.Gopher.UnitTests]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7191 — Fix fitness finding STD-602: Gopher sends the selector and its CRLF far enough apart that a server reading once resets the connection

## Goal

Finding STD-602 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-602 [Low] (new): Gopher sends the selector and its CRLF far enough apart that a server reading once resets the connection

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low. **Confidence:** Confirmed; it depends on timing. **Area:** gopher. **Platform:** Both.
- **Set-up:** a TCP server that calls `recv` once, sends `i\tx\r\n.\r\n` and closes.
- **Repro:** `curl -sS -m 5 gopher://127.0.0.1:P/1x`, 15 times.
- **Expected:** success. curl 8.24.0 failed 1 of 15 on Windows and 0 of 15 on Linux; its request normally arrives as one piece, `x\r\n`.
- **Actual:** exit 56 in 8 of 15 runs on Windows and 11 of 15 on Linux. On Linux the text is `Recv failure: Connection reset by peer`. The request always arrives as `x`, then `\r\n`. Servers that read a whole line are not affected.
- **Likely source:** `GopherProtocolHandler.cs`, which sends the selector and `LineEnd` separately.
- **Acceptance check:** a server that logs each `recv` sees one `x\r\n`, and the repro succeeds 15 of 15 times.

## Acceptance criteria

- [x] STD-602's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed in `fix(gopher): BL-7191`: the selector and its CRLF go in one write (same bytes on the wire). Built Curl against a
server that reads once (Windows): before, 15/15 exit 56 with `x` received; after, 15/15 exit 0 with `x\r\n`. curl 8.24.0
against the same server also sends two pieces: 10/15 exit 56, 5/15 exit 0. One wire difference: when `-D` refuses the
selector (exit 23), the CRLF has now been sent too. Gopher tests 187 passed/4 skipped (Windows; Linux sdk:10.0 too),
Console 3993 and Conformance 4713 passed; Gopher library 0 failing members.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 16d2f07d be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-24: Doing -> Done. CI run 51583511110 passed
