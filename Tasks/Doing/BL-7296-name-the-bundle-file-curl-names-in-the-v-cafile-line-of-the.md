---
id: BL-7296
title: Name the bundle file curl names in the -v CAfile line of the OpenSSL build
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: []
requirement: none
created: 2026-12-24
completed:
---
# BL-7296 — Name the bundle file curl names in the -v CAfile line of the OpenSSL build

## Goal

On the OpenSSL build `-v` names in its `CAfile:` line the bundle file that is trusted.

## Context

Measured by session lane 3 on 2026-12-24 beside BL-7263 on Linux: without `--cacert`, curl 8.24.0 (a static build with OpenSSL 4.1.1, and Debian's with OpenSSL 3.6.5) names `/etc/ssl/certs/ca-certificates.crt`, and Curl names `/cacert.pem` (`SslStreamTlsProvider.OpenSslDefaultCaCertificateFile`), a name taken from an older reference build. The path is set when curl is built, so other builds may name another; Curl looks for its bundle in `ServerCertificateVerification.DefaultCaBundleCandidates`.

## Acceptance criteria

- [ ] With a bundle file found, `-v` names that file, over TCP and HTTP/3, pinned by unit tests.
- [ ] What is named when none is found is decided and written in the ADR or `Internals.md`.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: b4c9c2a6 88d05211 c271975f.
