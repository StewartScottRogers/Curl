---
id: BL-7595
title: Write the bytes of an HTTP/2 DATA frame that a reset or close cuts short over TLS as curl does
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-29
completed:
---
# BL-7595 — Write the bytes of an HTTP/2 DATA frame that a reset or close cuts short over TLS as curl does

## Goal

Over TLS, Curl writes the same bytes of a DATA frame that never arrives whole as curl 8.24.0 does.

## Context

Found by lane 2 in BL-7593: curl writes the bytes of a DATA frame that a reset cuts short, and Curl dropped them. That was fixed for plain sockets only (`ReadAheadConnectionStream`); TLS was not measured.

## Acceptance criteria

- [ ] curl 8.24.0 is measured over `https://` with HTTP/2 on Windows (Schannel) and Linux (OpenSSL): half a DATA frame, then a reset, a TCP close and a TLS close_notify, with the bytes in one and in two TLS records.
- [ ] Curl's output bytes, exit code and `-v` lines are the same, or Notes say why they cannot be.
- [ ] Plain HTTP/2 with a close instead of a reset is measured too.
- [ ] Unit tests pin it.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 11b0a44a c1bb2930 6a1f8e66 5703cfaf c271975f efc6e1b7.
