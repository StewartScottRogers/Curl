---
id: BL-7133
title: Send the ERROR packet curl sends after receiving a TFTP ERROR mid-transfer
priority: Low
assignee: Claude
pipeline: protocol
depends-on: []
touches: [Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitTests]
requirement: none
created: 2026-12-22
completed: 2026-12-23
---
# BL-7133 — Send the ERROR packet curl sends after receiving a TFTP ERROR mid-transfer

## Goal

When the server answers a started TFTP transfer with an ERROR packet, Curl sends the same ERROR packet curl does before ending.

## Context

Measured during BL-7053 with curl 8.24.0 (`Record-CurlExchange.ps1 -Tftp -TftpReply 'ACK1=PACKET 0005...'`, and `DATA1=...` for an upload): after the server's ERROR, curl sends the datagram `00 05 00 01` (ERROR with the last block number). Read, not measured: Curl sends nothing (`FailWithErrorPacket` in `TftpDownload` and `TftpUpload`). An ERROR as the first reply was not measured.

## Acceptance criteria

- [x] Unit tests pin the datagrams sent after an ERROR for a started download, a started upload and an ERROR as the first reply, as measured from curl 8.24.0.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- 2026-12-23: Fixed. `TftpDownload` and `TftpUpload` sent nothing after a server ERROR. Measured with curl 8.24.0: started transfers answer `00 05 <last block acknowledged or sent>`, an ERROR as the first reply is answered with nothing. Tests in `TftpServerErrorReplyTests`. No ADR (no decision). Not measured: an ERROR after an unexpected first DATA block that was never acknowledged.

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 7a34522c c271975f.
- 2026-12-23: Doing -> Done. CI run 51298191849 passed on Windows, Linux and quality; macOS tests are skipped
