---
id: BL-7373
title: Accept a PKCS#12 MAC of more than 300000 iterations
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-26
---
# BL-7373 — Accept a PKCS#12 MAC of more than 300000 iterations

## Goal

A PKCS#12 file whose MAC has more iterations than the base class library allows is loaded when its passphrase is right.

## Context

Measured by session lane 4 on 2026-12-24 beside BL-7352: a file of `openssl pkcs12 -export -iter 400000` is used by curl 8.24.0 on Linux and on Windows (LibreSSL) and by the `curl.exe` of Windows, and Curl refuses it on both systems with exit 58 as a wrong passphrase. The cause is inferred, not traced: `X509CertificateLoader`'s limit on MAC iterations.

## Acceptance criteria

- [x] A unit test loads such a file for each `ClientCertificateLibrary` and refuses a wrong passphrase.
- [x] The built Curl uses the file on Windows and Linux.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Commit `fix(networking): BL-7373`. Cause: `Pkcs12LoaderLimits.MacIterationLimit` defaults to 300000. Built Curl uses a 400000-iteration file on Windows and Linux.

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: bad1ebb6 1de1a753 c271975f.
- 2026-12-26: Doing -> Done. CI run 52058054377 passed
