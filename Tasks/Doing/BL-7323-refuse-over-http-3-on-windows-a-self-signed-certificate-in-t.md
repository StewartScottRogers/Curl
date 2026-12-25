---
id: BL-7323
title: Refuse over HTTP/3 on Windows a self-signed certificate in the Windows stores as curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7323 — Refuse over HTTP/3 on Windows a self-signed certificate in the Windows stores as curl 8.24.0 does

## Goal

Over HTTP/3 on Windows a server certificate that is itself the trusted root ends as in curl 8.24.0.

## Context

Seen by session lane 3 on 2026-12-24 during BL-7276 on Windows with `--http3-only`, with and without `--ca-native`: a local server presented the self-signed .NET development certificate, which this computer's Windows stores trust (`CN=localhost`, not a CA). curl 8.24.0 (LibreSSL) exits 60 and Curl 0. Not measured: why LibreSSL refuses it (that it is no CA certificate is a guess), the same certificate named by `--cacert`, and a self-signed one that is a CA. Over TCP the Schannel build is the reference and is not affected.

## Acceptance criteria

- [ ] curl 8.24.0 is measured on Windows over HTTP/3 for a self-signed server certificate, CA and not, trusted through the Windows stores where one is there already and through `--cacert`, and an ADR names the cases.
- [ ] Curl gives the same exit codes, pinned by unit tests, or the ADR records why a difference stays.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 40a139c8 ffe7d0a7 c271975f.
