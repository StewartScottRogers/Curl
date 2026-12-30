---
id: BL-7633
title: Word a NUL byte in a header as curl does on each platform
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferMessages.cs]
requirement: none
created: 2026-12-29
completed:
---
# BL-7633 — Word a NUL byte in a header as curl does on each platform

## Goal

The exit 8 message for a NUL byte in a header is the one curl 8.24.0 prints on each platform.

## Context

Measured while doing BL-7626 with a CONNECT reply `HTTP/1.1 200 OK\r\n a\0b\r\n\r\n`: the official curl 8.24.0 Windows build (mingw, LibreSSL) prints `Nul byte in header`, a curl 8.24.0 OpenSSL build on Linux prints `NUL byte in header`; Curl prints `NUL byte in header` everywhere (`HttpProxyTunnel.NulByteInHeader`, `HttpTransferMessages.NulByteInHeader`). Only the CONNECT case was measured here; read the upstream source to learn whether the two texts differ by version or by build before changing either, and check what the Schannel build prints.

## Acceptance criteria

- [ ] A response head and a CONNECT reply with a NUL byte give the same stderr and `-v` line as curl on Windows and on Linux, each pinned by a unit test.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: cc7809a4 c271975f efc6e1b7.
