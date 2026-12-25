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
completed: 2026-12-24
---
# BL-7293 — Refuse a --capath root whose name a --cacert root shares as curl's OpenSSL build does

## Goal

Where a `--cacert` root and a `--capath` root share a subject name, Curl looks for the issuer as curl's OpenSSL build does.

## Context

Measured by session lane 3 on 2026-12-23 on Linux with curl 8.24.0 (OpenSSL 4.1.1 and 3.6.5), over TCP and HTTP/3: the file holds a root named X, the directory holds another root named X that signed the server's certificate, and all carry key identifiers. curl gives exit 60, the built Curl 0. curl's Windows build over HTTP/3 gives 60 too. OpenSSL does not look in the directory for a name the file holds. In one file or one directory both accept either root (`SameNamedRootsTests`). Both roots are ones the user named, so Curl trusts nothing it was not told to. On Windows without key identifiers curl also tries only one root of a name; what Curl does there was not run.

## Acceptance criteria

- [x] A `--capath` root is not used when a `--cacert` root has its subject name, pinned by a platform-neutral unit test, and roots of different names are still both used.
- [x] A server signed by either of two same-named roots in one file or one directory is still accepted.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Decision: ADR-1917. In the OpenSSL build `OpenSslCaFile.FollowedBy` takes from a directory only the certificates whose subject name nothing before it holds,
compared in OpenSSL's canonical form, and later `--capath` directories follow the same rule. An existing test had two CAs of one name in the file and the
directory and expected both; its second CA now has another name.

- Compared on 2026-12-24 on Linux over TCP: 13 cases of CA files, directories, their order and the default bundle give the same exit code, verify result and message
  in curl 8.24.0 (OpenSSL 4.1.1) and the built Curl. HTTP/3 was not compared again: lane 3's measurement above is the basis there.
- Six test rows failed on the unfixed code. Unit tests after the fix, on Linux and Windows: Networking 7,445 and 7,482 passed, Engine 3,707 and 3,717, Tls 1,633 and 1,633,
  none failed. Networking's Integration tests: 19 passed on Windows. Format is clean.
- Not measured: HTTP/3 on Windows with `--ca-native` when a root of the Windows stores has a directory root's name. Curl trusts both.
- Gates of Curl.Networking (`Measure-CodeQuality.ps1`): 0 failing members.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 990a9329 f16d1068 c271975f.
- 2026-12-24: Doing -> Done. CI run 51684503991 passed
