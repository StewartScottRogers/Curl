---
id: BL-6861
title: Close GF-0136 item(s): --connect-timeout ending a TLS handshake says Connection timed out after N milliseconds, as curl 8.24.0 (test1696 text, hand-probed)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferDeadline.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferMessages.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.Timeouts.cs]
requirement: none
created: 2026-12-17
completed: 2026-12-17
---
# BL-6861 — Close GF-0136 item(s): --connect-timeout ending a TLS handshake says Connection timed out after N milliseconds, as curl 8.24.0 (test1696 text, hand-probed)

## Goal

When --connect-timeout ends a TLS handshake (the connection is open, the handshake has not finished), Curl prints the text curl 8.24.0 prints for that phase, so a script that reads stderr sees the same line.

## Context

- Seen by gap run 2026-12-16_1923 (Windows report, gap-behaviour "notes"), measured by no upstream case: on a TLS handshake timeout (the setup of test1696) the reference prints "Connection timed out after 1006 milliseconds" and Curl prints "Connection timeout after 1003 ms".
- BL-6808 gave the TCP connect phase curl 8.24.0's "Connection timeout after N ms" (HttpTransferMessages); the TLS-handshake phase must keep "Connection timed out after N milliseconds" (the older text, still in HttpTransferMessages). Find which path HttpTransferDeadline takes for a handshake that outlasts --connect-timeout.
- First measure curl 8.24.0 on the platform's reference build (Record-CurlExchange.ps1, a server that accepts and never answers the handshake, --connect-timeout 1) and pin the measured text; do not trust the hand probe above.
- Part of umbrella GF-0136 (BL-6837), which closes only when a later gap analysis measures every item match.

## Acceptance criteria

- [x] A focused unit test in Curl.Original.Protocol.Http.UnitTests (HttpProtocolHandlerTests.Timeouts.cs) pins that a handshake outlasting --connect-timeout fails with exit 28 and the text curl 8.24.0 measured, and a TCP connect timeout still prints "Connection timeout after N ms".
- [x] The measured reference text and how it was measured are written in the task Notes.
- [x] dotnet build is clean and the fast tests of Curl.Original.Protocol.Http.UnitTests and Curl.Console.UnitTests pass.

## Notes

Measured 2026-12-17 on the Windows reference (PortableGit 2.98.0-rc2 ucrt64 curl 8.24.0, Schannel) with `--connect-timeout 1 -k -v https://127.0.0.1:<port>/` against a PowerShell TcpListener that accepts and never answers the ClientHello: `* Connection timed out after 1008 milliseconds`, `curl: (28) Connection timed out after 1008 milliseconds`. Source: lib/multi.c prints "Connection timed out after N milliseconds" for any phase still in MSTATE_CONNECTING after the TCP connect (cf-ip-happy.c's "Connection timeout after N ms" is only while the TCP connect is pending), so the text does not depend on the TLS backend (OpenSSL the same, no OSCondition needed). BL-6808's TCP-connect text is kept.

Fix: TcpConnector.ConnectWithinTimeoutAsync and HttpTransferDeadline.TimedOut use the "timed out after N milliseconds" text when the cancellation carries the open-TCP-connection result (what a cancelled TLS handshake carries). The real stall is detected in TcpConnector (resolve, dial, tunnel and handshake run under one limit); tests: HttpProtocolHandlerTests.Timeouts (deadline path, StalledConnector.StallsInHandshake) and the Networking handshake tests whose expectations had pinned the old 8.21 text.
## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: 0b6a5e79 1585c41e 24592c28.
- 2026-12-17: Doing -> Done. A handshake outliving --connect-timeout prints Connection timed out after N milliseconds, as curl 8.24.0; the TCP connect keeps its BL-6808 text
