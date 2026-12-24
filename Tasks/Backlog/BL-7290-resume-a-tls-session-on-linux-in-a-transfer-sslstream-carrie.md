---
id: BL-7290
title: Resume a TLS session on Linux in a transfer SslStream carries
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7290 — Resume a TLS session on Linux in a transfer SslStream carries

## Goal

On Linux a second connection of a run resumes the first one's session when `SslStream` carries the transfer, as curl 8.24.0 does.

## Context

Measured on 2026-12-23 in BL-7247, Linux containers, nginx 1.31.11 with tickets on, curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`), `-H "Connection: close"`.
Without `-v`, `--cert` or another option that picks the hand-built client: curl resumes the second URL (nginx `reused=r`, `%{num_certs}` 0). Curl makes full handshakes (`reused=.`, `%{num_certs}` 1), before and after BL-7247; no case resumed wrongly.
Not tested, likely cause: .NET on Linux caches a client session only when the options carry no `CipherSuitesPolicy`, and ADR-1802 always sets one. ADR-0140 decides which client carries a transfer; the hand-built one resumes.

## Acceptance criteria

- [ ] A plain second GET of one server in one run resumes on Linux, seen by the server and as `%{num_certs}` 0, and never across a peer or setting ADR-1877 tells apart.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
