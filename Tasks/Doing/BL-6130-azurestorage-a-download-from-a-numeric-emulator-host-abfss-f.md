---
id: BL-6130
title: AzureStorage: a download from a numeric emulator host (abfss://fs@0x7f000001) fails with curl: (6) instead of connecting to 127.0.0.1
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Extended.Protocol.AzureStorage.UnitLibrary/Requests/AzureStorageUrlMapping.cs, Curl.Extended.Protocol.AzureStorage.UnitTests/AzureStorageNumericEmulatorHostTests.cs]
requirement: none
created: 2026-11-28
completed:
---
# BL-6130 — AzureStorage: a download from a numeric emulator host (abfss://fs@0x7f000001) fails with curl: (6) instead of connecting to 127.0.0.1

## Goal

A download from an az, abfs or abfss URL whose host is a numeric spelling of an emulator's IPv4 address (0x7f000001, 127.1, 2130706433) connects to that address.

## Context

Found by BL-6118: `curl -k --oauth2-bearer T abfss://fs@0x7f000001:27015/x` (no --connect-to) fails `curl: (6) Could not resolve host: 0x7f000001` on Windows. AzureStorageUrlMapping reads the host as path-style (EXT-105, IsNumericIpv4Spelling) but passes url.Host as typed to the connection. An upload (-T) already connects, because UploadTransferUrl writes the dotted quad (ADR-1489).

## Acceptance criteria

- [ ] A unit test pins that mapping `abfss://fs@0x7f000001/x` yields the endpoint host `127.0.0.1`, path-style.
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 8700bc6e 3d836d5e.
