---
id: BL-7357
title: Word an HTTPS proxy that drops the connection during the TLS handshake as curl does
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7357 — Word an HTTPS proxy that drops the connection during the TLS handshake as curl does

## Goal

When an HTTPS proxy resets or closes the connection during the TLS handshake on Windows, Curl ends with curl 8.24.0's exit code and message, with and without `-k`.

## Context

Seen by session lane 3 on 2026-12-24 on Windows during BL-7336. surl v0.4.0-preview.32 was the MASQUE proxy, and dropped two connections itself ("no handshake within the head timeout of 30 s") while the computer was at full load:

- `--http3-only -k --masque https://127.0.0.1:<port>/...`: exit 7, `curl: (7) Unable to write data to the transport connection: An established connection was aborted by the software in your host machine..`
- the same with `--cacert` instead of `-k`: exit 35, `curl: (35) Recv failure: Connection was aborted`

The first is .NET's own text, with two full stops, which curl never prints. The two also differ in exit code. What curl 8.24.0 does here was not measured, nor were an HTTPS proxy without MASQUE or a server without a proxy.

## Acceptance criteria

- [ ] curl 8.24.0 for Windows is measured against an HTTPS proxy, and against a server, that resets the connection during the TLS handshake, with and without `-k`.
- [ ] Curl gives the same exit code and message in each case, and never .NET's own error text.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: 20ef5612 f9f45ffa 47f88e4b c271975f.
