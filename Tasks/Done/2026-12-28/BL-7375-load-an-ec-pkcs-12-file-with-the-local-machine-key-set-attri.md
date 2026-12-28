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
completed: 2026-12-26
---
# BL-7375 — Load an EC PKCS#12 file with the local machine key set attribute on Windows

## Goal

A PKCS#12 file with an EC key and the attribute `openssl pkcs12 -LMK` writes loads on Windows as in curl.

## Context

Measured by session lane 4 on 2026-12-24 beside BL-7352: the `curl.exe` of Windows (8.23.0, Schannel) loads the file, and Curl gives exit 58. The same file with an RSA key loads in both. That the import asks for rights a normal user lacks is a guess.

## Acceptance criteria

- [x] The cause is found and named in Notes.
- [x] A unit test loads the file on Windows.
- [x] The built Curl loads the file on Windows without administrator rights.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Commit `fix(networking): BL-7375`, ADR-1974. Cause: the attribute asks for the machine's key set, which a user without administrator rights cannot write; `UserKeySet` overrides it. Built Curl loads an EC `-LMK` file from a shell that is not elevated, as `curl.exe` does (both then exit 35).

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 8698620c d9246f17 12640a9f c271975f.
- 2026-12-26: Doing -> Done. CI run 52058054377 passed
