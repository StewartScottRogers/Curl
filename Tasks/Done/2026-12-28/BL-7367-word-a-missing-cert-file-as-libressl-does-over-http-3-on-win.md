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
completed: 2026-12-27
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

- [x] Notes state what curl 8.24.0 prints for a missing `--cert` and `--key` file and for a directory, per `--cert-type`, and unit tests pin the same text of Curl.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Lane 2, 2026-12-26. Measured with curl 8.24.0 for Windows (LibreSSL), `--http3-only`. `<lib>` is
  `could not load PEM client certificate from <file>, LibreSSL error <e>, (no key found, wrong passphrase, or wrong file format?)`
  (`ASN1` for `PEM` under `--cert-type DER`), exit 58.
  - `--cert` missing: PEM and DER `<lib>` with `error:02FFF002:system library:func(4095):No such file or directory`; P12
    `could not open PKCS12 file '<file>'`.
  - `--cert` a directory: PEM and DER `<lib>` with `error:02FFF00D:system library:func(4095):Permission denied`; P12 as missing.
  - `--cert` of type ENG or PROV (a `pkcs11:` URI included): `SSL_FILETYPE_ENGINE|PROVIDER not supported for certificate`, 58.
  - `--key` missing or a directory, PEM or DER: `unable to set private key file: '<file>' type PEM|DER`, 43.
  - `--key-type` P12: `file type P12 for private key not supported`, 58; ENG or PROV:
    `SSL_FILETYPE_ENGINE|PROVIDER not supported for private key`, 58.
  - Bad contents: empty or text PEM `09FFF06C ... no start line`, truncated `09FFF066`, bad base64 `09FFF064`; DER junk
    `0DFFF08E`, empty `0DFFF07B`, wrong tag `0DFFF0A8`.
- The strings live in `LibreSslCertificateFileError`, not `TlsFailureMessages`' constants (lane 6 had that file).

- Gates, 2026-12-27: `Measure-CodeQuality.ps1` on Networking and Cryptography over all consuming tests found one member, `LoadAsOpenSslBuild` at complexity 12, everything else 100%; split in "keep LoadAsOpenSslBuild inside the complexity gate", and re-measured with Networking's tests, it no longer fails.

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 554fbad1 c271975f.
- 2026-12-27: Doing -> Done. CI run 52074121370 passed
