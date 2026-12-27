---
id: BL-7095
title: Give the SslStream client curl 8.24.0's ssl/tls alert wording on a system OpenSSL that says sslv3 alert
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7095 — Give the SslStream client curl 8.24.0's ssl/tls alert wording on a system OpenSSL that says sslv3 alert

## Goal

On Linux, Curl prints curl 8.24.0's alert wording with and without `-v`, whatever OpenSSL the system has.

## Context

Measured 2026-12-22 while working BL-6997: in `mcr.microsoft.com/dotnet/sdk:10.0` Curl's `SslStream` client prints the system OpenSSL's `error:0A000410:SSL routines::sslv3 alert handshake failure` (also alerts 42 and 44), while `-v` (hand-built client) and `curlimages/curl:8.24.0` print `ssl/tls alert ...`. Exit codes agree. Decide first whether curl built against that system OpenSSL, which would print `sslv3 alert`, is the better match.

## Acceptance criteria

- [ ] An ADR records which wording Curl prints and why.
- [ ] Unit tests in `Curl.Networking.UnitTests` pin it for both TLS clients.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 2aae86e0 d541463e.
