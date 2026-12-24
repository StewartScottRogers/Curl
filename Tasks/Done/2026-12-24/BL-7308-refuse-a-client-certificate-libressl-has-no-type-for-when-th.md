---
id: BL-7308
title: Refuse a client certificate LibreSSL has no type for when the Windows build dials HTTP/3
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7308 — Refuse a client certificate LibreSSL has no type for when the Windows build dials HTTP/3

## Goal

With `--http3` on the build that matches the Windows curl, a `--cert` that is not RSA, RSASSA-PSS or EC is refused, as the official Windows build of curl refuses it.

## Context

Measured by session lane 4 on 2026-12-24 with the official Windows curl 8.24.0 (LibreSSL), `--http3-only -v`, beside BL-7259 (ADR-1892). An Ed25519 certificate with its own key gives exit 58 and the line `could not load PEM client certificate from ed25519.pem, LibreSSL error error:14FFF0F7:SSL routines:(UNKNOWN)SSL_internal:unknown certificate type, (no key found, wrong passphrase, or wrong file format?)`. Ed448, ML-DSA-44 and DSA certificates give exit 58 too; their text was not read. By reading the code, Curl's `QuicDialer` loads such a certificate; that was not run.

## Acceptance criteria

- [x] Unit tests pin exit 58 and the measured text for an Ed25519, Ed448, ML-DSA and DSA certificate.
- [x] The OpenSSL build still loads them.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Cause: `ClientCertificateLoader` judged a certificate as OpenSSL does whichever library dials. Fixed in the commit `fix(tls): BL-7308`, ADR-1914.
- Measured with the official Windows curl 8.24.0 over HTTP/3 with 38 files (PEM, DER, PKCS#12, and chains). The built Curl gives the same exit code and text for 33. The other five are PKCS#12 files under RC2, which BL-7316 covers.
- The new tests failed before the fix. Networking 7238 passed on Windows, Engine 3717, Console Tls and certificate tests 230. On Linux Engine 3707 passed, and Networking 7194 with 7 failures that were there before this change (Punycode names and `FindViolation_OpenSslBuildSmtpUtf8Mailbox...`, in the .NET SDK container). Every member changed is inside the gates.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: c9753257 82aa80d7 c271975f.
- 2026-12-24: Doing -> Done. CI run 51641410961 passed
