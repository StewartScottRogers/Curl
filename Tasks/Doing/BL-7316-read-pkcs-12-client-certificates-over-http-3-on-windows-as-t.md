---
id: BL-7316
title: Read PKCS#12 client certificates over HTTP/3 on Windows as the LibreSSL curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs, Transfer/Networking/Curl.Networking.UnitLibrary/Pkcs12LegacyEncryption.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7316 — Read PKCS#12 client certificates over HTTP/3 on Windows as the LibreSSL curl does

## Goal

`--http3-only --cert-type P12` in the Windows build accepts and refuses the files the LibreSSL build of curl does.

## Context

Measured by session lane 4 on 2026-12-24 beside BL-7305 (ADR-1893) with the official curl 8.24.0 for Windows (LibreSSL), over TCP with TLS 1.2 and 1.3. `ClientCertificateLibrary.LibreSsl` is how the loader knows this dial. What Curl does is read from its code; it was not run for these rows.

| File | curl | Curl |
| --- | --- | --- |
| An RSASSA-PSS key under RC2, RC4, DES, Blowfish or CAST5 | exit 0 | exit 58: the hand-built reader decrypts none of them |
| A file without a MAC | exit 58, `mac absent` | accepted |

## Acceptance criteria

- [ ] Both rows are measured with curl 8.24.0 on Windows and with Curl, over HTTP/3, and recorded in this task.
- [ ] Unit tests pin curl's exit code for each row in the Windows build's HTTP/3 dial.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 7db98a9f ebf760cb c271975f.
