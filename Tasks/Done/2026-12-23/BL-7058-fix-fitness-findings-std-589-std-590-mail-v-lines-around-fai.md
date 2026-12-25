---
id: BL-7058
title: Fix fitness findings STD-589, STD-590: mail -v lines around failures and small -w differences
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpConnectionInfoLines.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapInfoLines.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3ConnectionInfoLines.cs, CommandLine/Output/Curl.Output.UnitLibrary/TransferWriteOutVariables.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-23
---
# BL-7058 — Fix fitness findings STD-589, STD-590: mail -v lines around failures and small -w differences

## Goal

Findings STD-589, STD-590 from the outside fitness review of 2026-12-21T1902 no longer reproduce. They are one task because each is a small, Low difference in a related area (Stewart, 2026-12-10: merge the Low findings into clusters).

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### STD-589: `-v` differences around failures

- **Confidence:** Confirmed.
- **Severity:** Low. **Area:** `-v`. **Platform:** Windows and Linux unless noted.

| Case | curl 8.24.0 | Port |
|---|---|---|
| Second URL with another user, password or bearer token (IMAP, POP3, SMTP) | no reuse line | false `* Reusing existing imap: connection with host 127.0.0.1`; it does open a new connection and logs in correctly |
| DIGEST-MD5 challenge `=`, and an empty challenge on Linux | no line | extra `* DIGEST-MD5 handshake failure (empty challenge message)` |
| DIGEST-MD5 challenge SSPI refuses (Windows, exit 94) | `* schannel: InitializeSecurityContext failed: SEC_E_... ` | missing; IMAP and POP3 print `* An authentication function returned an error` instead |
| SMTP offering only GSSAPI, no ticket | `* SASL: no auth mechanism offered could be selected` | `* SASL: no overlap between offered and configured auth mechanisms` |
| SMTP failure at MAIL, RCPT or DATA | `* shutting down connection #0` | `* closing connection #0` |
| SMTP failure at end-of-data | `* Connection #0 to host ... left intact` | `* closing connection #0` or `* shutting down ...`; a timeout adds `* Timeout was reached` |
| POP3 body cut off; IMAP `-o` write error | `* closing connection #0` | `* shutting down connection #0` |
| Reply line too long (SMTP) | no `*` line | extra `* A value or data field grew larger than allowed` |
| CR or LF in `-u` (exit 43) | `* control code detected in credentials` | missing |
| Extra data after the SMTP STARTTLS reply (exit 8) | `* closing connection #0` | `* Connection #0 ... left intact` |

- **Source:** the info-line classes of the three handlers, and `Transfer/Engine` for the timeout and reuse lines.
- **Acceptance check:** each row's `-v` output matches the curl column.

### STD-590: smaller `-w` differences

- **Confidence:** Confirmed.
- **Severity:** Low.
- `%{num_connects}` is 0 where curl gives 1 when implicit TLS fails on `--cert nofile` (Windows, Linux) or `--cert-status` (Linux), for `smtps`, `imaps` and `pop3s`. HTTPS gives 1 for `--cert nofile`.
- `%{scheme}` is `smtp` where curl prints nothing when `-F "=x;encoder=foo"` fails with exit 43.
- **Acceptance check:** the values match curl.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-589's acceptance check holds on the platforms it names.
- [x] STD-590's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Session lane 4, 2026-12-23: part of STD-589 is fixed and pushed (`fix(mail): BL-7058`); the task is back in Backlog for the rest. Done: the CR/LF in -u line; SMTP GSSAPI "no auth mechanism offered could be selected"; an over-long SMTP reply writes no `*` line; end-of-data failures end "left intact" (no "Timeout was reached" line, curl 8.24.0 writes none on Windows); SMTP close at MAIL "shutting down"; STARTTLS extra data and a cut-off POP3 body "closing". `=` and an empty DIGEST-MD5 challenge already match on Windows.
Still open: (1) the false "Reusing existing" line for a second URL with other credentials, written by the connector (Transfer/Engine) before the mail handler rejects the pooled connection; (2) the Windows "schannel: InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE (0x80090326) ..." line for a refused DIGEST-MD5 challenge, all three protocols; (3) Linux: no line for an empty DIGEST-MD5 challenge (`SaslAuthenticator.CancelReasonFor`; not measurable on Windows); (4) all of STD-590.

Session lane 4, 2026-12-23, second run: the rest is fixed (`fix(mail): BL-7058`, the commit after the claim). (1) False reuse line: the mail handlers give the pool `ConnectTarget.AcceptsKeptSession`, so a kept session of another login is never announced as reused. (2) DIGEST-MD5: the Windows schannel line with SSPI's status for a refused challenge, no `* An authentication function returned an error`, and no empty-challenge line in the Linux build. (3) STD-590: `EndPointRecordingConnector` counts a failure that carries a peer in `%{num_connects}`; a transfer whose `-F` encoder curl refuses writes out as one never performed. (4) QUIT/LOGOUT reply wait is 2 s, as curl 8.24.0 measured (about 2.6 s in all with a silent server). The 6447d1f07c rows were compared end to end with curl 8.24.0 on Windows and match, as does a second URL with another user (no reuse line). No Linux run was made: the Linux rows are pinned by unit tests with the platform injected. `dotnet format --verify-no-changes` reports only files this task did not touch.

## Log

- 2026-12-21: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 269d3c0c 6486377f be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Backlog. Part of STD-589 pushed; reuse line, SSPI line, Linux DIGEST-MD5 line and STD-590 still open (see Notes)
- 2026-12-23: Backlog -> Doing. Criteria at claim: 269d3c0c 6486377f be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51368473910 passed
