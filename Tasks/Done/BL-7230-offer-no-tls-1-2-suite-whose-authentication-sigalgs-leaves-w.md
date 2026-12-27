---
id: BL-7230
title: Offer no TLS 1.2 suite whose authentication --sigalgs leaves without a scheme in the OpenSSL build
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/CurvesAndSignatureAlgorithms.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-27
---
# BL-7230 — Offer no TLS 1.2 suite whose authentication --sigalgs leaves without a scheme in the OpenSSL build

## Goal

`--sigalgs` naming DSA schemes alone under `--tls-max 1.2` ends as curl 8.24.0 on OpenSSL ends it.

## Context

Found in BL-7142 (ADR-1797), measured on 2026-12-23 on Linux with curl 8.24.0 on OpenSSL 4.1.1 against `openssl s_server`:

- `--sigalgs DSA+SHA256 --tls-max 1.2`, and `--sigalgs DSA+SHA1 --tls-max 1.2 --ciphers DEFAULT@SECLEVEL=0`: curl sends no hello and says
  `error:0A0000B5:SSL routines::no ciphers available`. Curl sends the hello, and the server's alert ends it. Both exit 35.

Read, not measured: OpenSSL leaves out every suite whose authentication (RSA, ECDSA, DSS) no offered scheme can sign for, so an RSA-only list
would also drop the ECDHE-ECDSA suites from the hello. Measure the suites offered under `--sigalgs RSA+SHA256` and `ECDSA+SHA256` first.
A unit test of these cases must not wait for a server: while Curl still sends the hello, the test hangs.

## Acceptance criteria

- [x] The two cases above fail before the hello with curl's message, pinned by unit tests.
- [x] The TLS 1.2 suites offered under an RSA-only and an ECDSA-only `--sigalgs` list match what curl 8.24.0 was measured to offer.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Measured with curl 8.24.0 and OpenSSL 3.5.10: the TLS 1.2 suites keep an authentication only when a scheme signs for it (RSA covers static-RSA suites, Ed25519 and Ed448 count as ECDSA, anonymous suites stay); the same holds when TLS 1.3 is offered too. `--sigalgs DSA+SHA256` and `DSA+SHA1` with `DEFAULT@SECLEVEL=0`, under `--tls-max 1.2`, send no hello and are `no ciphers available`.
- `HandBuiltTlsProvider.cs` changed besides the task's `touches`: it is where the suites and the schemes meet.

## Log

- 2026-12-23: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 8f57d4ef b83a0326 c271975f.
- 2026-12-27: Doing -> Done. CI run 52149492548 passed
