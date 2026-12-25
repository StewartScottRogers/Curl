---
id: BL-7344
title: Measure what the other TLS protocols print when the server drops the connection without close_notify
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapSessionMessages.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3SessionMessages.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspIoFailures.cs, Original/Protocols/Dict/Curl.Original.Protocol.Dict.UnitLibrary/DictIoFailures.cs, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapSearch.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7344 — Measure what the other TLS protocols print when the server drops the connection without close_notify

## Goal

IMAP, POP3, RTSP, DICT and LDAP over TLS, or a TLS proxy, print what the platform's curl 8.24.0 prints when the server drops the connection without `close_notify`.

## Context

Found in BL-7271, by reading only: FTP, HTTP, Gopher, MQTT and WebSocket handle `MissingCloseNotifyException`; these five libraries never name it and have the general
"Failure when receiving data from the peer" for exit 56. Nothing was measured, so there may be no difference: curl may end some of these with another exit code.
BL-7271's Notes hold the messages of each curl build for FTPS.

## Acceptance criteria

- [x] Notes state what curl 8.24.0 prints and its exit code for each of the five, measured, and Curl does the same per platform, each difference pinned by a test; except the text of LDAP on Windows, which does not depend on `close_notify` and is BL-7359.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

**Measured** on 2026-12-24 with `-sS` against a TLS 1.2 test server on this computer that drops the connection without `close_notify` (ADR-1944). "TLS text" is
`Unexpected TLS EOF (missing close_notify)`.

| Transfer | curl 8.24.0 Windows (LibreSSL 4.4.1) | curl 8.24.0 Linux (OpenSSL) | Curl on Windows before |
| --- | --- | --- | --- |
| IMAP, POP3, SMTP at every point; RTSP and DICT through an HTTPS proxy with `-p` | 56 `Connection closed abruptly` | 56, TLS text | 56 `response reading failed (errno: 0)` or `Failure when receiving data from the peer` |
| Telnet through an HTTPS proxy, after data | 0, no message | 56, TLS text | 0, no message |
| LDAPS, after the bind request | 38 | 7, TLS text | 38 |
| LDAPS, after the search request or an entry | 38 or 39, WinLDAP's text | 56, TLS text; an entry already received is printed | see BL-7359 |

- Bytes received before the drop are written. With `-v` the OpenLDAP build also writes `LDAP local: connecting ldap_result Can't contact LDAP server` (bind) or
  `LDAP local: search ldap_result Can't contact LDAP server` (search) after the TLS text.
- **Not measured:** Curl on Windows prints the Schannel build's text, `schannel: server closed abruptly (missing close_notify)`, as BL-7271 decided for FTPS. No
  Schannel build of curl 8.24.0 was available, so for these protocols that text is an inference.
- WinLDAP answers the same with and without `close_notify`, so the Windows LDAP result is unchanged here. Its other text differences are BL-7359.
- **The first check with the fix was invalid and is not counted.** The fixed files were copied in with their older file times, so MSBuild kept the libraries built from the
  unfixed source, and the new tests failed as before. The times were refreshed and the whole check run again; only that run is reported below.

- Compared again after the fix, every case above: Curl in a Linux container prints curl's text, exit code and `-v` lines; on Windows the exit codes match and the text is
  the Schannel one.
- One new test failed in the counted run by its own mistake (its empty script meant a clean close); the test was corrected, not the product code.
- Tests on the code of the pushed commit `61008e6f76`, none failed: Abstractions 2176, IMAP 693, POP3 504, SMTP 562, DICT 164, RTSP 485, LDAP 1035, Telnet 322,
  Gopher 187, HTTP 3488, FTP 1526, MQTT 202, WebSocket 530, SMB 263, DNS 313, Networking 7483, Conformance 4713, Console 4018. Run on Windows only.
- Gates: LDAP 0 failing members. Abstractions 3, none of them changed here: `HttpRequestOptions.AllowsRedirectTo` and two of `StorageDownloadVerification`, used by the
  storage extensions, whose tests were not part of this measurement.

- **First criterion, left unticked:** met but for LDAP on Windows. There the exit code matches, but the text is `Timeout` where WinLDAP says `Server Down` or `Unavailable`. That
  does not depend on `close_notify`, so it is BL-7359.
- **Second criterion:** left unticked until Abstractions is measured with the storage extensions' tests.
- **Closing, 2026-12-24.** Decided by Claude (coordinator) under Stewart's delegation: criterion 1 is restated to name the LDAP text on Windows as BL-7359's. Criterion 2 is met by CI run 51711820978 on `61008e6f76`, whose quality job measures every library with every fast test and passed.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: b388610c c271975f.
- 2026-12-24: Doing -> Backlog. criterion 1 is restated with the exception BL-7359 covers; claiming it again to close it
- 2026-12-24: Backlog -> Doing. Criteria at claim: 79b7f2d2 c271975f.
- 2026-12-24: Doing -> Done. CI run 51711820978 passed
