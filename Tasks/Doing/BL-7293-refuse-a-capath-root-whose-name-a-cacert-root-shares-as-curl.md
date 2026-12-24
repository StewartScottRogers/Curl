---
id: BL-7293
title: Refuse a --capath root whose name a --cacert root shares as curl's OpenSSL build does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.CaCertificates.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7293 — Refuse a --capath root whose name a --cacert root shares as curl's OpenSSL build does

## Goal

Where a `--cacert` root and a `--capath` root share a subject name, Curl looks for the issuer as curl's OpenSSL build does.

## Context

Measured by session lane 3 on 2026-12-23 on Linux with curl 8.24.0 (OpenSSL 4.1.1 and 3.6.5), over TCP and HTTP/3: the file holds a root named X, the directory holds another root named X that signed the server's certificate, and all carry key identifiers. curl gives exit 60, the built Curl 0. curl's Windows build over HTTP/3 gives 60 too. OpenSSL does not look in the directory for a name the file holds. In one file or one directory both accept either root (`SameNamedRootsTests`). Both roots are ones the user named, so Curl trusts nothing it was not told to. On Windows without key identifiers curl also tries only one root of a name; what Curl does there was not run.

## Acceptance criteria

- [ ] A `--capath` root is not used when a `--cacert` root has its subject name, pinned by a platform-neutral unit test, and roots of different names are still both used.
- [ ] A server signed by either of two same-named roots in one file or one directory is still accepted.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 990a9329 f16d1068 c271975f.
