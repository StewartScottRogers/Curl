---
id: BL-6130
title: AzureStorage: a download from a numeric emulator host (abfss://fs@0x7f000001) fails with curl: (6) instead of connecting to 127.0.0.1
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Extended.Protocol.AzureStorage.UnitLibrary/Requests/AzureStorageUrlMapping.cs, Curl.Extended.Protocol.AzureStorage.UnitTests/AzureStorageNumericEmulatorHostTests.cs, Curl.Extended.Protocol.AzureStorage.UnitTests/Requests/AzureStorageUrlMappingTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6130 — AzureStorage: a download from a numeric emulator host (abfss://fs@0x7f000001) fails with curl: (6) instead of connecting to 127.0.0.1

## Goal

A download from an az, abfs or abfss URL whose host is a numeric spelling of an emulator's IPv4 address (0x7f000001, 127.1, 2130706433) connects to that address.

## Context

Found by BL-6118: `curl -k --oauth2-bearer T abfss://fs@0x7f000001:27015/x` (no --connect-to) fails `curl: (6) Could not resolve host: 0x7f000001` on Windows. AzureStorageUrlMapping reads the host as path-style (EXT-105, IsNumericIpv4Spelling) but passes url.Host as typed to the connection. An upload (-T) already connects, because UploadTransferUrl writes the dotted quad (ADR-1489).

## Acceptance criteria

- [x] A unit test pins that mapping `abfss://fs@0x7f000001/x` yields the endpoint host `127.0.0.1`, path-style.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- `AzureStorageUrlMapping` writes a numeric IPv4 spelling as its dotted quad, for `az` too (ADR-1490).
- "Path-style" for `abfs[s]` means the emulator host gets no suffix and the file system stays in the path; `AccountInPath` is read only by Blob operations.
- Added `Requests/AzureStorageUrlMappingTests.cs` to touches: it pinned the typed spelling. No other task in Doing names the project.
- Verified: build clean, fast tests green, `dotnet format` clean on both projects, quality run 0 failing members, and the built curl now exits 7 connecting to 127.0.0.1 instead of 6.

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 8700bc6e 3d836d5e.
- 2026-11-28: Doing -> Done. A numeric emulator host in an az, abfs or abfss URL is connected to as its dotted quad
