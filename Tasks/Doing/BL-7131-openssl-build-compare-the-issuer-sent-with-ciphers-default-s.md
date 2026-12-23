---
id: BL-7131
title: OpenSSL build: compare the issuer sent with --ciphers DEFAULT@SECLEVEL=1 with curl
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.ClientCertificateIssuer.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7131 — OpenSSL build: compare the issuer sent with --ciphers DEFAULT@SECLEVEL=1 with curl

## Goal

With `--ciphers DEFAULT@SECLEVEL=1` the OpenSSL build sends the issuer of a lone `--cert` certificate when, and only when, curl 8.24.0 does.

## Context

Found while measuring BL-7118 on Linux. The client certificate `u1024` has a 1024-bit issuer, `--cacert` lists that issuer, and the server is
`openssl s_server -verify 5`. With `--ciphers DEFAULT@SECLEVEL=1` curl 8.24.0 (OpenSSL 4.1.1) sent the client certificate alone; Curl sent the issuer too.
Both exit 0. Without `--ciphers` both exit 35 with `ca key too small`. The cause was not looked into, and a 2048-bit issuer at that level was
not tried. See ADR-1735.

## Acceptance criteria

- [ ] What curl 8.24.0 sends at `@SECLEVEL=0` and `=1`, with a 1024-bit and a 2048-bit issuer, over TLS 1.2 and 1.3, is recorded in the notes.
- [ ] Curl sends the same, pinned by a unit test, or ADR-1735 says why not.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 5f3a30b5 f815ffcf c271975f.
