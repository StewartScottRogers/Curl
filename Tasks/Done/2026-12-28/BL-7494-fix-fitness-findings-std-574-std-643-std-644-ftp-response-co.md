---
id: BL-7494
title: Fix fitness findings STD-574, STD-643, STD-644: FTP response code, extra PWD, 227 range and -v line differences
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpConnectPhaseLimit.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpTransferMessages.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7494 — Fix fitness findings STD-574, STD-643, STD-644: FTP response code, extra PWD, 227 range and -v line differences

## Goal

STD-574, STD-643, STD-644 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### STD-574 [Low] (PARTLY FIXED): FTP `%{response_code}` after a silent or unreadable reply keeps the previous code

- Confidence: Confirmed
- Protocol/area: ftp write-out
- Repro: server silent at PASS: `curl -sS -m 2 -w "[%{response_code}]" ftp://127.0.0.1:P/f`. Also a server that answers USER, PASS, PWD, TYPE, SIZE, EPSV or RETR with a line `junk` and then waits (`-m 4`).
- Expected (8.24.0): `[000]`, exit 28.
- Actual: the previous reply's code (331 at PASS, 220, 230, 229, 200, 257, 213), exit 28. The `server response timeout` text now matches.
- Likely location: `FtpSession.cs` / `FtpConnectPhaseLimit.cs`.
- Acceptance check: `[000]`.

### STD-643 [Low] (new): FTP: an extra `PWD` after `SITE NAMEFMT 1`, and a 227 reply with a number over 255 is exit 14

- Confidence: Confirmed
- Protocol/area: ftp
- Repro: (a) server answers PWD `257 "QSYS"`, SYST `215 OS/400 is the remote`, SITE `200 ok`: `curl -sS ftp://127.0.0.1:P/f` and compare the server's command log. (b) server refuses EPSV and answers PASV `227 Entering (999,0,0,1,1,1)`: `curl -sS ftp://127.0.0.1:P/f`.
- Expected: (a) `USER, PASS, PWD, SYST, SITE NAMEFMT 1, EPSV`. (b) 8.24.0 (which ignores the 227 address) tries port 257 and gives exit 7.
- Actual: (a) a second `PWD` follows `SITE NAMEFMT 1`. (b) `(14) Could not interpret the 227-response`, exit 14.
- Likely location: `FtpSession.cs` (login sequence and 227 parsing).
- Acceptance check: server log and exit code match curl.

### STD-644 [Low] (new): FTP `-v` lines are missing after login refusals and `-z` skips, and extra after a short download

- Confidence: Confirmed
- Protocol/area: ftp -v
- Repro: `curl -sv -m 5 ftp://127.0.0.1:P/f` against a scripted server: (a) `421` to USER; (b) `332` to PASS; (c) `332` to PASS and `200` to ACCT with `--ftp-account z`; (d) `-z "1 Jan 2030"` with MDTM 2020; (e) `SIZE` 100, 26 bytes sent.
- Expected (8.24.0): (a) `* closing connection #0`; (b) `* ACCT requested but none available` then the closing line; (c) `* ACCT rejected by server: 200` then the closing line; (d) `* Remembering we are in directory ""` and `* Connection #0 to host ... left intact`; (e) no "Remembering" line.
- Actual: (a)-(d) the lines are missing; (e) an extra `* Remembering we are in directory ""`.
- Likely location: `FtpSession.cs`, `FtpTransferMessages.cs`.
- Acceptance check: `-v` stderr matches apart from ports.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-574's acceptance check holds on the platforms it names.
- [x] STD-643's acceptance check holds on the platforms it names.
- [x] STD-644's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

Fixed in 46bd051fda and 8fb6734a5c. Cause: an unread reply left the previous reply code in %{response_code}; SITE NAMEFMT 1
asked for a second PWD on any 2xx instead of 250; a 227 reply's six numbers were only sought at the start of a number; several
-v end lines differed. Measured against curl 8.24.0 on Windows and on Linux (byo-curl, identical). No ADR needed: the change
follows curl. CI run 52234041125 passed.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 5dc4a6fc d9c580a1 06c1f0fd 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-28: Doing -> Done. CI run 52239115230 passed
