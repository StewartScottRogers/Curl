---
id: BL-7376
title: Word the refusal of a PKCS#12 file as curl does for a partial block and for a cipher Windows lacks
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-26
---
# BL-7376 — Word the refusal of a PKCS#12 file as curl does for a partial block and for a cipher Windows lacks

## Goal

The message of exit 58 is curl's for the PKCS#12 files below.

## Context

Measured by session lane 4 on 2026-12-24 beside BL-7352. A ciphertext that is empty or no whole number of blocks: curl 8.24.0 on Linux says `error:1C80006B:Provider routines::wrong final block length`, Curl `error:1C800064:Provider routines::bad decrypt`. On Windows over TCP, a file under a cipher Windows does not have: the `curl.exe` of Windows says `schannel: Failed to import cert file <file>, last error is 0x80090005` when the key is under it and `0x80090020` when the certificates are, Curl `password is bad`. That curl also refuses files under single DES, PBES1, RC2 and PBES2 with triple DES, which Curl loads; whether to go on loading them is to be decided here.

## Acceptance criteria

- [x] Unit tests pin each message.
- [x] The built Curl prints curl's message for each file on Windows and Linux.
- [x] Notes or an ADR say what was decided for the files Curl loads and the `curl.exe` of Windows refuses.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Commit `fix(networking): BL-7376`, ADR-1975. Decided: Curl refuses over TCP on Windows what the `curl.exe` of Windows refuses (PBES1, and PBES2 with anything but AES-CBC). Built Curl prints curl's message for each measured file on Windows and Linux.

## Log

- 2026-12-24: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: 1e413af4 0f5f9c04 9fde41d3 c271975f.
- 2026-12-26: Doing -> Done. CI run 52063939510 passed
