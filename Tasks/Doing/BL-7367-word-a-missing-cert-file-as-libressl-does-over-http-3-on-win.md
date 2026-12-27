---
id: BL-7367
title: Word a missing --cert file as LibreSSL does over HTTP/3 on Windows
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7367 — Word a missing --cert file as LibreSSL does over HTTP/3 on Windows

## Goal

Over HTTP/3 on Windows, a `--cert` file that does not exist is reported with the words curl 8.24.0's LibreSSL build uses.

## Context

Found in BL-7330, outside its scope. Measured on 2026-12-24 with `-sv -k --http3-only -E Z:/no-such.pem`; both exit 58 with the same other lines:

- curl 8.24.0, Windows (LibreSSL 4.4.1): `could not load PEM client certificate from Z:/no-such.pem, LibreSSL error error:02FFF002:system library:func(4095):No such file or
  directory, (no key found, wrong passphrase, or wrong file format?)`
- Curl: the same line with `OpenSSL error error:80000002:system library::No such file or directory`.

`TlsFailureMessages` already words other unusable certificates as LibreSSL (ADR-1932, BL-7308); `ClientCertificateLoader` does not for a missing file. An unreadable file or
a directory, a missing `--key`, and the DER and P12 types were not measured.

## Acceptance criteria

- [ ] Notes state what curl 8.24.0 prints for a missing `--cert` and `--key` file and for a directory, per `--cert-type`, and unit tests pin the same text of Curl.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 554fbad1 c271975f.
