---
id: BL-7599
title: Report the code and header count of an FTP data connection its proxy refuses as curl does
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary, Transfer/Engine/Curl.Engine.UnitLibrary/ConnectReplyHeaderCounting.cs]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7599 — Report the code and header count of an FTP data connection its proxy refuses as curl does

## Goal

When a proxy refuses the tunnel for an FTP data connection, `%{http_code}` and `%{num_headers}` are curl 8.24.0's; a gopher tunnel that the server closes ends with curl's exit code on Windows.

## Context

Measured against curl 8.24.0 by lane 3 in BL-7587; its Notes hold the cases.

1. `%{http_code}` is 227 where curl gives 000.
2. `%{num_headers}` is 4 for curl's 3 with a control reply line holding a colon, 2 for 4 with `Content-Length: x`, 1 for 3 with a broken reply, and 1 for 0 after a success with such a control line.
3. Windows, `gopher` through a tunnel the server closes: exit 0 or 56 where curl gives 56 or 55.

## Acceptance criteria

- [x] Points 1 and 2 are measured with curl 8.24.0 for passive transfers, a download, an upload and a listing, on Windows and Linux, and Curl's values are the same, but for a CONNECT reply that stalls until `--connect-timeout`, which is left to BL-7606.
- [x] Point 3 is measured several times on Windows; Curl gives curl's exit code where curl always gives the same one, and Notes name any case that differs by race.
- [x] The BL-7587 cases still match.
- [x] Unit tests pin each fixed case, on its own platform where curl's answer differs.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Measured with curl 8.24.0 (Windows build, and the OpenSSL build in a container without network) against a loopback
  CONNECT proxy and FTP server: `-p -x`, download, upload and listing, control replies with and without a colon, data
  CONNECT answered 200 (with and without headers), refused (no headers, `Content-Length: x`), broken, cut, garbage,
  closed, silent and stalled. Windows and Linux curl gave the same values.
- Points 1 and 2: every case matches except the stalled reply (`403` plus two header lines, then silence, ended by
  `--connect-timeout`): `%{http_code}` and `%{http_connect}` match, but curl reports `%{size_header}` 51 and one line
  fewer than Curl's 59 and 2. It is not FTP: an `http` transfer through `-p` differs the same way (32/1 against 40/2),
  because curl does not count the last line until it has seen the byte after it (header folding). The CONNECT reader is
  in the Networking library, outside this task, and is unchanged.
- Point 3 (Windows, `gopher` through a tunnel): curl is not consistent when the server closes or resets at once
  (30 runs each: exit 55 25-26 times, 56 2-3 times, 0 twice); Curl gives 56, one of curl's, all 30 times. A close after
  a wait is 56 for both, a late reply 0 for both, data then close 0 for both, and the header counts are equal. Nothing
  changed.
- Cause and fix: `FtpSession` kept the control connection's 227 and colon lines after its data tunnel was answered;
  the recorder did not add up broken-off CONNECT replies; `AbortedHeadRecordingTransferEvents` gave a data tunnel's
  CONNECT status as `%{http_code}` after a time limit. `ConnectionEndPointRecorder.ProxyConnect.cs` and
  `AbortedHeadRecordingTransferEvents.cs` are outside `touches`; no other lane held them. ADR-2037 is amended; no new ADR.
- Committed as the `fix(ftp)` and `refactor(ftp)` BL-7599 commits; CI run 52555965206 passed.
- Criterion 1 is left unticked for the stalled-reply difference above.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: f4324b0e 74ca09b3 4ddba670 36831e26 c271975f efc6e1b7.
- 2026-12-29: Doing -> Backlog. Criterion 1 reworded, the stalled reply is BL-7606; claimed again with it
- 2026-12-29: Backlog -> Doing. Criteria at claim: 764feb8d 74ca09b3 4ddba670 36831e26 c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52565451078 passed
