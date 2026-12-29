---
id: BL-7597
title: Write the -v lines of a TLS connection that ends abruptly as curl does
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-29
completed:
---
# BL-7597 — Write the -v lines of a TLS connection that ends abruptly as curl does

## Goal

When a TLS connection ends without close_notify or with a reset, Curl writes curl 8.24.0's `-v` lines of that platform's build.

## Context

Measured by lane 2 in BL-7595; exit codes and output bytes already match.

1. Windows: Curl leaves out `* schannel: server closed abruptly (missing close_notify)`, over HTTP/1.1 as well (against System32 curl 8.23.0, Schannel).
2. Linux: Curl leaves out the OpenSSL build's `OpenSSL SSL_read: ...` and `OpenSSL SSL_write: ...` lines, and the `[5 bytes data]` record lines do not match.

## Acceptance criteria

- [ ] Windows: measured against curl 8.24.0's Schannel build for a TCP close and a reset, before and inside a body, over HTTP/1.1, and Curl's lines are the same.
- [ ] Linux: measured against curl 8.24.0's OpenSSL build for the same cases over HTTP/1.1 and HTTP/2, and Curl's lines are the same.
- [ ] Unit tests pin each line on its own platform.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 71e9566e e4280475 486d87ff c271975f efc6e1b7.
