---
id: BL-7145
title: Trust /etc/ssl/certs beside --cacert in the OpenSSL build as curl 8.24.0 does
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.CaCertificates.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7145 — Trust /etc/ssl/certs beside --cacert in the OpenSSL build as curl 8.24.0 does

## Goal

The OpenSSL build accepts a server certificate that leads to a root in `/etc/ssl/certs` when `--cacert` is given, as curl 8.24.0 does.

## Context

Found in BL-7138, measured on 2026-12-23 on Linux with curl 8.24.0 (OpenSSL 4.1.1).

- `curl --cacert root.crt https://example.com`, where `root.crt` is an unrelated test root, exits 0. The same over HTTP/3. `-v` names
  `CApath: /etc/ssl/certs` beside the `CAfile`.
- Curl trusts only the `--cacert` file, so it refuses the same server.

This makes Curl accept more certificates, so measure again before changing it. Also measure `--capath` given with `--cacert`, which may replace the
default directory.

## Acceptance criteria

- [ ] The accepted and refused cases are measured with curl 8.24.0 and named in an ADR.
- [ ] The OpenSSL build gives the same exit codes over TCP and HTTP/3; the Schannel build is unchanged. Pinned by unit tests.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Measured, not started (2026-12-23, lane 3; scripts and results in `handoff/lane-3/trust`). curl.se's static Linux 8.24.0 (over TCP and HTTP/3) and Debian's
8.24.0-rc2 (TCP) search `/etc/ssl/certs` by hashed name beside `--cacert`, `CURL_CA_BUNDLE` and `--proxy-cacert`; not the bundle file there. `--capath` (an empty directory
too) replaces it; `SSL_CERT_DIR` does not. The directory's `<hash>.r0` lists are used with `--crlfile`. The curlimages, byo-curl and Fedora 8.21 builds
do not trust it. A CA blob was not measured, so leave it unchanged.
Plan: `CaCertificateDirectories()` gives `DefaultCaCertificateDirectory` when `HasCaCertificates`, without a blob or `--capath`. Trap: `QuicDialer` on Windows judges
`--cacert` as the OpenSSL build, so it must have no default directory there.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: f03add2f fe2da772 c271975f.
