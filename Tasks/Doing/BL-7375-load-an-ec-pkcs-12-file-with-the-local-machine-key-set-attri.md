---
id: BL-7375
title: Load an EC PKCS#12 file with the local machine key set attribute on Windows
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-24
completed:
---
# BL-7375 — Load an EC PKCS#12 file with the local machine key set attribute on Windows

## Goal

A PKCS#12 file with an EC key and the attribute `openssl pkcs12 -LMK` writes loads on Windows as in curl.

## Context

Measured by session lane 4 on 2026-12-24 beside BL-7352: the `curl.exe` of Windows (8.23.0, Schannel) loads the file, and Curl gives exit 58. The same file with an RSA key loads in both. That the import asks for rights a normal user lacks is a guess.

## Acceptance criteria

- [ ] The cause is found and named in Notes.
- [ ] A unit test loads the file on Windows.
- [ ] The built Curl loads the file on Windows without administrator rights.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 8698620c d9246f17 12640a9f c271975f.
