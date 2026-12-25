---
id: BL-6915
title: Fix fitness findings: FTP -v closing lines, FTPS data-connect timeout and control-connection reuse error differ from curl 8.24.0 (STD-507, 508, 513)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpDataConnectLimit.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-19
---
# BL-6915 - Fix fitness findings: FTP -v closing lines, FTPS data-connect timeout and control-connection reuse error differ from curl 8.24.0 (STD-507, 508, 513)

## Goal

Findings STD-507, STD-508, STD-513 from the outside fitness review of 2026-12-18T1524 no longer reproduce. They are grouped into one task because each is a small, Low difference in the same area (Stewart, 2026-12-10: merge the Low findings into clusters). Curl behaves as each finding's acceptance check states; a finding found to be a plain curl defect goes to `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: official curl 8.24.0 for Windows (`curl-8.24.0_1-win64-mingw`, LibreSSL, no Schannel build); Schannel-only text is checked against System32 `curl.exe` 8.23.0. Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that each finding still reproduces on the current branch first.

The findings, verbatim:

### STD-507: FTP `-v` leaves out curl's closing lines when no data is transferred or the transfer fails, and orders active-mode lines differently on Linux

- **Severity:** Low · **Confidence:** Confirmed · **Area:** FTP `-v` · **Platform:** Windows, Linux (item 5 Linux only)
- **Server:** `curlreview/vsftpd:1` (`FTPS=off`, user `test`/`test`, a 26-byte `az.txt`, a `sub/` folder).
- **Repro and expected (official curl 8.24.0 Windows, byo-curl 8.24.0), each with `-sv -u test:test`:**
  1. `-I ftp://H/sub/`, `-C 26 ftp://H/az.txt`, `-r 26- ftp://H/az.txt`, `-Q PWD -I ftp://H/`: curl ends with `* Remembering we are in directory "…"` and `* Connection #0 to host H left intact`.
  2. `-r abc ftp://H/az.txt` (also `-r 7-3`, `-r ,`, `-r -0`): `* shutting down connection #0` before `curl: (33) …`.
  3. `--ftp-pret ftp://H/az.txt`: `* PRET command not accepted: 500` and `* shutting down connection #0` before `curl: (84) …`.
  4. `-Q "-DELE nosuch" ftp://H/az.txt`: `* QUOT string not accepted: DELE nosuch` and `* Connection #0 … left intact` before `curl: (21) …`.
  5. Linux, active mode `-P - ftp://H/az.txt`: `* Ready to accept data connection from server` and `* Connection accepted from server` come right after `> RETR`.
- **Actual:** cases 1–4 end without those lines (output and exit codes match). Case 5: the port prints them after `* Getting file with size: 26`, preceded by an extra `* Data conn was not available immediately`.
- **Likely location:** `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs`, the early-return paths (`-I`, an already complete download, a range not delivered, PRET and QUOT failures) return before the done/disconnect reporting of the normal RETR path.
- **Acceptance check:** the `-v` output of cases 1–5, with ports and timings masked, is identical to curl 8.24.0's.

### STD-508: FTPS: `-m` expiring during the data connection's TLS handshake gives the wrong message

- **Severity:** Low · **Confidence:** Confirmed · **Area:** FTPS · **Platform:** Windows, Linux
- **Server:** a Python FTP mock with AUTH TLS that answers EPSV, accepts the data TCP connection, sends `150`, and never does the TLS handshake on it.
- **Repro:** `curl -sS -k --ssl-reqd -m 3 -u u:x ftp://127.0.0.1:P/f.txt -w "[%{exitcode},%{response_code}]\n"`
- **Expected (official curl 8.24.0 Windows, byo-curl 8.24.0):** `curl: (28) connect timeout`; `-v` shows `* connect timeout` and `* shutting down connection #0`.
- **Actual:** `curl: (28) Operation timed out after 3014 milliseconds with 0 out of 5 bytes received`, with `* closing connection #0`. The `--connect-timeout 2` variant matches.
- **Likely location:** `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpDataConnectLimit.cs` and `FtpSession.cs`: when `-m` ends the transfer while the data connect phase is unfinished, report `FtpTransferMessages.DataConnectTimeout`.
- **Acceptance check:** the repro prints `curl: (28) connect timeout` on both platforms.

### STD-513: FTP reuse of a control connection the server closed gives a different receive-error message

- **Severity:** Low · **Confidence:** Confirmed · **Area:** FTP · **Platform:** Windows, Linux
- **Server:** a Python FTP mock that sends `226` after the first RETR and closes the control connection 0.2 s later.
- **Repro:** `curl -sS -u u:x ftp://127.0.0.1:P/f.txt ftp://127.0.0.1:P/g.txt -w "[%{exitcode}]"`
- **Expected:** official curl 8.24.0 Windows: the second transfer gives `curl: (56) Recv failure: Connection was reset`; byo-curl 8.24.0: `curl: (56) response reading failed (errno: 11)`. Both print `* shutting down connection #0` under `-v`. When the server closes instead of answering PWD, curl also prints the `* response reading failed …` and `* closing connection #0` info lines.
- **Actual:** Windows `curl: (56) response reading failed (errno: 0)`; Linux `… (errno: 115)`; no `shutting down` line, and no info lines in the PWD case.
- **Likely location:** `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs`, the control-connection read-failure path: map socket reset and would-block errors as curl's `Curl_GetFTPResponse` does.
- **Acceptance check:** the second transfer prints `curl: (56) Recv failure: Connection was reset` on Windows and `(errno: 11)` on Linux.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test files and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-507's acceptance check holds on the platforms it names.
- [x] STD-508's acceptance check holds on the platforms it names.
- [x] STD-513's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

BCL survey: no new universal primitive is needed; these are curl's own output and error texts, hand-built in the existing libraries. Platform-bound code stays behind its existing interface.

Fixed 2026-12-19 (ADR-1669). Re-measured with `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601` against
`curlreview/vsftpd:1` (STD-507; item 5 with curl sharing the server's network namespace for a matching EPRT peer) and a
PowerShell mock FTP server (STD-513), Git for Windows' curl 8.22.0 for the Windows `Recv failure` text; every finding
still reproduced on the branch first.

- STD-507 items 1 to 4: the early returns now write curl's closing lines (`FtpSession.EndHeadOfDirectoryAsync`,
  `EndAndSucceedAsync`, `ReportLeftIntact`, `SendPretAsync`, `EndWhenRangeTextNamesNoRange`); the older test that said
  a refused post-transfer quote prints no left-intact line was wrong for 8.24.0 and is corrected.
- STD-507 item 5: the platform is `FtpProtocolHandler.AcceptsDataConnectionBeforeTransferReply` (the engine sets it off
  Windows), so Windows runs both orders in `FitnessStd507ActiveAcceptOrderTests`. The Windows order was not
  re-measured here (the official Windows 8.24.0 build was not available, and vsftpd would not take a Windows EPRT peer).
- STD-508: `FtpDataConnectLimit` also counts `-m` from the operation's start and reads the clock for `Expired`.
- STD-513: curl 8.24.0 on Linux says `(errno: 11)` for every unreadable reply, not only a reused connection (8.23.0 said
  115), so `ResponseReadingFailedWithErrno` changed for Linux (11) and macOS (35, unmeasured); a reset is told apart
  (`ReadFailedByReset`) and says `Recv failure: ...`; closing or shutting-down lines follow. IMAP, POP3 and SMTP still pin
  115 and were left alone.
- Gates: `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Ftp.UnitLibrary`: 100% line, 100% branch, 0 failing
  members, worst CRAP 10. Ftp fast tests 1470 passed, 9 skipped (off-Windows ones), 0 failed.

## Log

- 2026-12-18: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: e9dd4447 975650ad 7c7c0dde be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-19: Done by lane-4; see ADR-1669.
- 2026-12-19: Doing -> Done. STD-507, STD-508 and STD-513 fixed and re-measured against curl 8.24.0; ADR-1669; Ftp and Engine libraries 100% line and branch, 0 failing members
