---
id: BL-7215
title: Write curl 8.24.0 -v lines Curl still misses on FTP range and TLS failures
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/ITransferProgress.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/TransferProgressCountersResetTests.cs, Transfer/Core/Curl.Core.UnitLibrary/LowSpeedWatchdog.cs, Transfer/Core/Curl.Core.UnitLibrary/MaxTimeWatchdog.cs, Transfer/Core/Curl.Core.UnitTests/WatchdogCountersResetTests.cs, Transfer/Engine/Curl.Engine.UnitLibrary/CallbackTransferProgress.cs, Transfer/Engine/Curl.Engine.UnitLibrary/TransferProgressRecorder.cs, Transfer/Engine/Curl.Engine.UnitTests]
requirement: none
created: 2026-12-23
completed: 2026-12-27
---
# BL-7215 — Write curl 8.24.0 -v lines Curl still misses on FTP range and TLS failures

## Goal

Curl's `-v` output for the FTP cases below equals curl 8.24.0's.

## Context

Measured 2026-12-23 while doing BL-7052 (`Record-CurlExchange.ps1 -Ftp`, curl 8.24.0 official Windows build). Curl
lacks: `* Excess found writing body: excess = 21, size = -1, maxdownload = 5, bytecount = 5` for `-r 0-4` when
`SIZE` answers 500 and the file is longer than the range; `* closing connection #0` when the TLS handshake after
`AUTH` fails (`AUTH=334`, exit 35); `* [FTP] connected` under `--trace-config ftp`. Without `-s`, a missing file
(`SIZE` and `RETR` 550) draws two progress meter rows in curl and one in Curl.

## Acceptance criteria

- [x] Each case above is re-measured with curl 8.24.0 and Curl writes the same lines, pinned by a unit test each.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Done in f67810a6bf, session lane 6, 2026-12-27. Each case was measured again first with curl 8.24.0 (Windows, OpenSSL build); all four were still open.
- Range: the `Excess found writing body` line follows the data, and `-v` shows the whole read, not only the part inside the range.
- `closing connection #0` is written when the handshake after `AUTH` fails, and also when `--ssl-reqd` is refused, a reply is
  pipelined behind `AUTH` or `--max-filesize` stops a download of unknown size; the last also writes its `Exceeded the maximum` line.
- `[FTP] connected` is written after the connect phase.
- Meter: curl resets its counters as FTP's transfer phase begins (`Curl_pgrsReset`), which draws a second zero row for every FTP
  transfer, not only for a missing file. `ITransferProgress.ReportCountersReset` does that. An empty download draws its done rows, and the
  meter ends before the line saying what became of the connection.
- Not covered here, filed as new tasks: the rest of curl 8.24.0's `--trace-config ftp` lines, and the same second zero row for
  IMAP, POP3 and SMTP.

## Log

- 2026-12-23: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 9f15d717 c271975f efc6e1b7.
- 2026-12-27: Doing -> Done. CI run 52159915533 passed
