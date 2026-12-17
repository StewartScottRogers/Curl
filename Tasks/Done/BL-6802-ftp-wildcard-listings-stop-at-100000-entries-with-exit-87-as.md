---
id: BL-6802
title: FTP wildcard listings stop at 100000 entries with exit 87, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpFileListParser.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6802 — FTP wildcard listings stop at 100000 entries with exit 87, as curl 8.24.0

## Goal

An FTP wildcard listing with more than 100000 matching entries fails with exit 87 and the verbose line `Reached maximum number of dir entries (100000)`, as curl 8.24.0.

## Context

Filed by BL-6785 (ADR-1641 step 3). Upstream `ftplistparser: cap the max amount of wildcard entries [111]`: `lib/ftplistparser.c` `if(add && count >= MAX_FTP_DIR_ENTRIES (100000)) { infof(data, "Reached maximum number of dir entries (%d)"); add = FALSE; result = CURLE_FTP_BAD_FILE_LIST; }`. Not measured with a real server: the curl tool never sets CURLOPT_WILDCARDMATCH, so only the library API reaches it, and no C compiler is at hand; the source is the evidence. `FtpFileListParser.Keep` has no cap.

## Acceptance criteria

- [x] The 100001st selected entry ends the parse with `FtpBadFileList` and the info line; the first 100000 stay.
- [x] A focused unit test in Curl.Original.Protocol.Ftp.UnitTests pins it.
- [x] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

Confirmed against `lib/ftplistparser.c` at curl-8_24_0: the cap tests the selected-entry count after the fnmatch and chained-link filters, `CURLE_FTP_BAD_FILE_LIST` (87), info line as filed. `FtpFileListParser.Keep` now fails on the 100001st selected entry and sets `FailureInfo`; `FtpSession.FailListing` reports it. No upstream case reaches it (the curl tool never sets CURLOPT_WILDCARDMATCH), so no ratchet entry. Quality measured from Curl.Original.Protocol.Ftp.UnitTests only.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: dc6956ff 73375fb7 5f6ca825.
- 2026-12-16: Doing -> Done. FtpFileListParser caps selected entries at 100000 (exit 87 plus info line), tests and gates green
