---
id: BL-6430
title: Libcurl xferinfo callback gets dltotal from the FTP SIZE reply during the RETR wait again (regression in v0.4.0-preview.10, Surly report)
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/ITransferProgress.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Transfer/Engine/Curl.Engine.UnitLibrary/CallbackTransferProgress.cs, Transfer/Core/Curl.Core.UnitLibrary/LowSpeedWatchdog.cs, Transfer/Core/Curl.Core.UnitLibrary/MaxTimeWatchdog.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6430 — Libcurl xferinfo callback gets dltotal from the FTP SIZE reply during the RETR wait again (regression in v0.4.0-preview.10, Surly report)

## Goal

During an FTP download whose size the server reported (SIZE or the 150 reply), Libcurl's `CURLOPT_XFERINFOFUNCTION` callback sees `dltotal` equal to that size while the transfer waits for the data after `RETR`, as v0.4.0-preview.8 and curl 8.23.0 do, instead of 0.

## Context

Surly bug report `Z:\repos\Surly\Documentation\Bug-Reports\2026-12-05T1400-Curl-bug-report.md`, item 2, all platforms. Recipe `ftp-abort-from-a-progress-callback`: a 1,000,000-byte file served by `surl --allow-anonymous --directory site --fault "delay;stage=command;command=RETR;path=/slow.bin;ms=3000" ftp://127.0.0.1:<port>/`; a Libcurl program sets `CURLOPT_XFERINFOFUNCTION` and gives up after 2 s printing `dlnow` of `dltotal`. preview.8 (`e3ec942795`) printed `0 of 1000000`; preview.10 (`5742d1e64c`) prints `0 of 0`. Find the commit between those two that changed when the FTP handler (or the engine's progress state) publishes the expected download size — e.g. a change to stamp pretransfer/starttransfer or progress reporting (BL-6406 touched sftp/mqtt stamps) — and restore publishing the size before the data wait. Start at `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary` and the progress meter's download total.

## Acceptance criteria

- [x] A unit test drives an FTP download whose SIZE reply is 1000000 with the data held after `RETR`, and pins that the progress callback sees `dltotal` 1000000 before any data arrives.
- [x] The cause (the commit between `e3ec942795` and `5742d1e64c`) is named in Notes.
- [x] `dotnet build` is clean and the fast tests of the changed projects are green.

## Notes

Cause: no commit between e3ec942795 and 5742d1e64c changed this. `FtpSession` reported progress only after data arrived (`ReportDownloaded` after each read) in both builds, so no sink got the SIZE count while the reply to `RETR` was held; the diff of `FtpSession.cs`, `CallbackTransferProgress.cs`, `ProgressHoldTicker.cs` and `ManagedEasyTransfer.Parsed.cs` across the range touches no progress reporting (BL-6406, the nearest suspect, only moves sftp and mqtt timing stamps). It is a gap against curl 8.23.0, not a deliberate retarget: lib/ftp.c `ftp_state_retr` calls `Curl_pgrsSetDownloadSize` with the SIZE count before sending `RETR`, so xferinfo sees `dltotal` during the wait. Fix: a new default-bodied `ITransferProgress.ReportDownloadSizeKnown(long)`, called by `FtpSession.RetrieveAsync` before `RETR` for a file download of known size; `CallbackTransferProgress` stores it as the download total without calling the callback (the once-a-second hold tick and the next report carry it); the two watchdog progress wrappers pass it on.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 9023e619 73ef5258 1f55dff0.
- 2026-12-05: Fixed: dltotal is the SIZE count during the RETR wait.
- 2026-12-05: Doing -> Done. dltotal is the FTP SIZE count during the RETR wait, as curl 8.23.0 ftp_state_retr does
