---
id: BL-7118
title: Add the issuer from the default trust store to a lone --cert certificate on the OpenSSL build
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateIssuer.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.ClientCertificateIssuer.cs, Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicHandshakeFailures.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7118 — Add the issuer from the default trust store to a lone --cert certificate on the OpenSSL build

## Goal

With a `--cert` file of one certificate and no `--cacert`, the OpenSSL build sends the certificate's issuer too when the default trust store lists it, as curl 8.24.0 does.

## Context

Found while fixing BL-7064 (ADR-1735), which adds the issuer from `--cacert`, `--capath`, `CURL_CA_BUNDLE` and `SSL_CERT_FILE` only.

Measured on Linux with curl 8.24.0 (OpenSSL 4.1.1, default CApath `/etc/ssl/certs`): with that folder replaced, in a private mount namespace, by a hashed folder of a root and an intermediate, curl sent the client certificate and the intermediate; Curl sent the client certificate alone.
Not measured: HTTP/3 (`QuicDialer` adds no issuer even from `--cacert`), macOS, and a store with several certificates of the issuer's name.

`ClientCertificateIssuer.Complete` takes the anchors; `HandBuiltTlsProvider.WithIssuer` passes them. The system store is not in them, because .NET's chain engine reads it by itself.

## Acceptance criteria

- [x] A lone client certificate whose issuer only the default trust store lists is sent with that issuer, pinned by a unit test in `Curl.Networking.UnitTests` that injects the store.
- [x] What curl 8.24.0 sends over HTTP/3 with the issuer in `--cacert` is measured, and Curl matches it or the notes say why not.
- [x] ADR-1735's consequences are brought up to date.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Fixed in the commit titled `fix(networking): BL-7118 find a lone --cert certificate's issuer in the default trust store`; ADR-1735 is updated.

Measured on Linux with curl 8.24.0 (OpenSSL 4.1.1), with `/etc/ssl/certs` replaced in a private mount namespace, over TLS (`openssl s_server`)
and HTTP/3 (a .NET `QuicListener`):

| Issuer listed in | Option | curl sends the issuer |
|---|---|---|
| hashed `/etc/ssl/certs` | none, or `--cacert` with another root | yes |
| `ca-certificates.crt` there | `--capath` | yes |
| either | `-k` | no |
| `--cacert` or `--capath` | HTTP/3 | yes; on Windows (LibreSSL) no |
| `--cacert`, 1024-bit issuer | HTTP/3 | exit 60, `Failed to connect to ... SSL peer certificate or SSH remote key was not OK` |

Curl was the same in each of these on Linux after the fix. Not measured: macOS, and the bundle with no trust option (the curl used has its
bundle built in). Several issuers of one name are pinned by a BL-7064 unit test only.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: b235269d 3e946c8d d7b65310 c271975f.
- 2026-12-22: Doing -> Done. CI run 51258512249 passed on Windows, Linux and quality; macOS tests are skipped
