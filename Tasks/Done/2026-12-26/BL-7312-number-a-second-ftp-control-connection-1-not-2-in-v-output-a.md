---
id: BL-7312
title: Number a second FTP control connection 1, not 2, in -v output as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp, Transfer/Networking]
requirement: none
created: 2026-12-24
completed: 2026-12-26
---
# BL-7312 — Number a second FTP control connection 1, not 2, in -v output as curl does

## Goal

`curl -v` numbers a second FTP control connection as curl 8.24.0 does.

## Context

Seen while fixing BL-7217. Three FTP URLs of logins `one`, `two`, `one` on one server: curl 8.24.0 writes `left intact` for connections #0, #1 and #0; Curl writes #0, #2 and #0. Before that fix it wrote #0, #2, #4. That the data connection takes a number is a guess, not checked. Re-measure with `Record-CurlExchange.ps1` or a loopback FTP server.

## Acceptance criteria

- [x] The three URLs above give the connection numbers curl 8.24.0 gives.
- [x] A focused unit test in the fixed library's `.UnitTests` project pins the numbering.

## Notes

Session lane 2, 2026-12-26. Cause: FTP's passive data connection, opened through `PoolingConnector.Over`, took a connection number; curl 8.24.0 numbers none. It now carries -1. Measured with a loopback FTP server and the three URLs: curl 8.24.0 and Curl both write `left intact` for #0, #1, #0 and `conn_id` 0, 1, 0. Test: `Over_OpensThroughTheGivenConnectorWithoutTakingAConnectionNumber`. Gate measured from Curl.Networking.UnitTests coverage alone: no `PoolingConnector` member fails. No ADR.

Seen in the whole reach run, not fixed: `ResolveAsync_Rfc9250Section4_2_SendsEachQueryOnItsOwnClientBidirectionalStreamEndedWithFin` (Curl.Extension.EncryptedDns.UnitTests) failed once after 6 s on a loaded computer.

## Log

- 2026-12-24: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: 5e087225 9c221f35.
- 2026-12-26: Doing -> Done. CI run 51918803256 passed
