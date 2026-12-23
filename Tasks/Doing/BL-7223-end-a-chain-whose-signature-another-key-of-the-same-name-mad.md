---
id: BL-7223
title: End a chain whose signature another key of the same name made with exit 35 as the OpenSSL build of curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7223 — End a chain whose signature another key of the same name made with exit 35 as the OpenSSL build of curl 8.24.0 does

## Goal

A server chain whose issuer has the trusted root's name but another key ends over TCP as curl 8.24.0 on OpenSSL 4.1.1 ends it.

## Context

Seen in BL-7138, measured on 2026-12-23 on Linux over TCP against `openssl s_server`: an ECDSA P-256 server certificate `CN=localhost` issued by
`CN=Test OCSP CA`, with `--cacert` or `--capath` naming a different root of that same name.

- curl exits 35, `curl: (35) TLS connect error: error:030000EA:digital envelope routines::provider signature failure`.
- Curl exits 60, `curl: (60) SSL certificate problem: certificate signature failure`.

Both refuse the server. Not measured: an RSA chain, HTTP/3, `-v`, and what curl does under `-k`. The cause in curl was not looked for: it may be a
defect of that OpenSSL release, which then belongs in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

## Acceptance criteria

- [ ] The case is measured for ECDSA and RSA, and either matched and pinned by unit tests or recorded as a curl defect with the reason.
- [ ] No certificate curl 8.24.0 refuses becomes accepted.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: af5205d9 f13a31c5 c271975f.
