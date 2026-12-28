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
completed: 2026-12-26
---
# BL-7095 — Give the SslStream client curl 8.24.0's ssl/tls alert wording on a system OpenSSL that says sslv3 alert

## Goal

On Linux, Curl prints curl 8.24.0's alert wording with and without `-v`, whatever OpenSSL the system has.

## Context

Measured 2026-12-22 while working BL-6997: in `mcr.microsoft.com/dotnet/sdk:10.0` Curl's `SslStream` client prints the system OpenSSL's `error:0A000410:SSL routines::sslv3 alert handshake failure` (also alerts 42 and 44), while `-v` (hand-built client) and `curlimages/curl:8.24.0` print `ssl/tls alert ...`. Exit codes agree. Decide first whether curl built against that system OpenSSL, which would print `sslv3 alert`, is the better match.

## Acceptance criteria

- [x] An ADR records which wording Curl prints and why.
- [x] Unit tests in `Curl.Networking.UnitTests` pin it for both TLS clients.

## Notes

Done by session lane 6 on 2026-12-26 in commit `485a249440`.

- What this task saw was already gone: since BL-7274 (ADR-1878) every connection off Windows runs on the hand-built client, which says `ssl/tls alert`. Checked in `mcr.microsoft.com/dotnet/sdk:10.0` (OpenSSL 3.0.13) against an `openssl s_server` that answers `handshake_failure`: the same text with and without `-v`, before and after this commit.
- The commit makes the texts `TlsFailureMessages` keeps for `SslStream` in the OpenSSL build agree, during the handshake and once connected. No connection uses them today.
- ADR-1982 has the decision: one text on every computer, and not the one curl would have if it were built with that computer's OpenSSL.
- Tests: `OpenSslAlertWordingTests`, for both TLS clients.

## Log

- 2026-12-22: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 2aae86e0 d541463e.
- 2026-12-26: Doing -> Done. CI run 52063939510 passed
