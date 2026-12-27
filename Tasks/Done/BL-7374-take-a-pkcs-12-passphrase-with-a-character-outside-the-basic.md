---
id: BL-7374
title: Take a PKCS#12 passphrase with a character outside the basic multilingual plane as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-26
---
# BL-7374 — Take a PKCS#12 passphrase with a character outside the basic multilingual plane as curl does

## Goal

A PKCS#12 file whose passphrase holds a character such as an emoji opens where curl opens it.

## Context

Measured by session lane 4 on 2026-12-24 beside BL-7352 with files .NET wrote under the passphrase k, U+1F511, y: curl 8.24.0 on Linux and the `curl.exe` of Windows use the file. Curl refuses it on both systems with exit 58, as a wrong passphrase. curl 8.24.0 with LibreSSL on Windows refuses it too. The cause is not known.

## Acceptance criteria

- [x] The cause is found and named in Notes.
- [x] A unit test loads such a file where OpenSSL and Schannel are matched and refuses it where LibreSSL is.
- [x] The built Curl gives curl's exit code for it on Windows and Linux.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Commit `fix(networking): BL-7374`, ADR-1974. Cause: `X509CertificateLoader` rejects the MAC of a passphrase holding a surrogate pair, on Windows and Linux, for files written by .NET on Windows and by OpenSSL; RFC 7292's UTF-16BE derivation verifies them. `Pkcs12MacCheck` checks it by hand, except where LibreSSL is matched, which refuses as curl with LibreSSL does.

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 8698620c 097c7615 88ee495b c271975f.
- 2026-12-26: Doing -> Done. CI run 52058054377 passed
