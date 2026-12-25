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
completed: 2026-12-23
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

- [x] The accepted and refused cases are measured with curl 8.24.0 and named in an ADR.
- [x] The OpenSSL build gives the same exit codes over TCP and HTTP/3; the Schannel build is unchanged. Pinned by unit tests.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Done by session lane 3 (2026-12-23). Commit: "fix(tls): BL-7145 trust /etc/ssl/certs beside a CA file in the OpenSSL build". Decision: ADR-1866, amending ADR-1796, with curl's table.
Cause: `ServerCertificateVerification.CaCertificateDirectories` read a directory for `--capath` only.
Curl published for linux-x64 was compared in WSL against nginx on this computer, over TCP and HTTP/3, `/etc/ssl/certs` being a private mount: `--cacert` alone, with an empty `--capath`, with
`--capath /etc/ssl/certs` and unusable, `CURL_CA_BUNDLE`, `SSL_CERT_DIR` and `--crlfile` all give curl's exit codes. `--proxy-cacert` was not run with Curl. `--capath` alone differs, as before (BL-7263).
Six of the 13 new tests fail without the change.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: f03add2f fe2da772 c271975f.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
