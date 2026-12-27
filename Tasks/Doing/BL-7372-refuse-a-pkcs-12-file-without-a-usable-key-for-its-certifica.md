---
id: BL-7372
title: Refuse a PKCS#12 file without a usable key for its certificate on Windows as Schannel curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7372 — Refuse a PKCS#12 file without a usable key for its certificate on Windows as Schannel curl does

## Goal

Over TCP on Windows, a `--cert` PKCS#12 file that gives its certificate no private key is refused as curl refuses it.

## Context

Measured by session lane 4 on 2026-12-24 beside BL-7352 (ADR-1933), with files made for the purpose. A file with a certificate alone, with the key of another certificate, or with the key inside a nested SafeContents bag: the `curl.exe` of Windows (8.23.0, Schannel) gives exit 58, `schannel: Failed to get certificate from file <file>, last error is 0x80092004`; Curl goes on without a client certificate and gives exit 0. BL-7352 left that alone, because files Windows' own import takes had to keep working. On Linux curl 8.24.0 uses the key in the nested bag, and Curl refuses it with exit 58.

## Acceptance criteria

- [ ] A unit test pins exit 58 and the message for the certificate alone, the key of another certificate and the nested bag on Windows.
- [ ] A unit test loads the nested bag's key where OpenSSL and LibreSSL are matched, once curl 8.24.0 is measured for each.
- [ ] The built Curl gives curl's exit code for the three files on Windows and Linux.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 9a08a7fe 05898288 f0d259e9 c271975f.
