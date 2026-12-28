---
id: BL-7377
title: Load a PKCS#12 client certificate whose EC key has explicit curve parameters on Linux
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary]
requirement: none
created: 2026-12-24
completed: 2026-12-27
---
# BL-7377 — Load a PKCS#12 client certificate whose EC key has explicit curve parameters on Linux

## Goal

A PKCS#12 file with an EC certificate and key that spell out the curve's parameters is presented on Linux as curl presents it.

## Context

Measured by session lane 4 on 2026-12-24 beside BL-7352: with files of `openssl ecparam -name prime256v1 -param_enc explicit`, curl 8.24.0 on Linux sends the certificate, and Curl gives exit 0 without sending it.

## Acceptance criteria

- [x] A unit test loads such a file and signs with its key.
- [x] The built Curl sends the certificate on Linux.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Lane 2, 2026-12-26 (ADR-1988). curl 8.24.0 on Linux sends the certificate on prime256v1, secp384r1 and secp521r1 and none on
  secp256k1; Curl sent none. .NET's `SslStream` does not sign with an explicit-parameter key; `Pkcs12EcKeyCurve` names the
  curve on the OpenSSL and LibreSSL paths. The `curl.exe` of Windows fails all four with exit 35, so Schannel is unchanged.
  Not measured: explicit-parameter keys in PEM or DER files.

- Gates, 2026-12-27: `Measure-CodeQuality.ps1` on Networking and Cryptography over all consuming tests found one member, `LoadAsOpenSslBuild` at complexity 12, everything else 100%; split in "keep LoadAsOpenSslBuild inside the complexity gate", and re-measured with Networking's tests, it no longer fails.

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: becadbf8 5e797e25 c271975f.
- 2026-12-27: Doing -> Done. CI run 52074121370 passed
