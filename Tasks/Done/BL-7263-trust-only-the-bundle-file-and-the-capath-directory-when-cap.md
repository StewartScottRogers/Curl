---
id: BL-7263
title: Trust only the bundle file and the --capath directory when --capath is given without a CA file on the OpenSSL build
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7263 — Trust only the bundle file and the --capath directory when --capath is given without a CA file on the OpenSSL build

## Goal

On the OpenSSL build `--capath` without `--cacert` trusts curl's bundle file and the directory given, and not `/etc/ssl/certs` by hashed name.

## Context

Measured on Linux by session lane 3 on 2026-12-23 beside BL-7145 (ADR-1866), over TCP and HTTP/3: with `--capath <directory>` alone, a server whose root is only in `/etc/ssl/certs` under its hashed name gives curl 8.24.0 exit 60 and Curl 0. Roots in the bundle file and in the directory given are 0 in both. Read, not proved: Curl takes the system store there, and .NET reads that directory for it.

## Acceptance criteria

- [x] `--capath` alone refuses a root only the default hashed directory holds (exit 60) and accepts one in the bundle file or in the directory given, pinned by unit tests.
- [x] `SSL_CERT_FILE` and `SSL_CERT_DIR` keep their measured effect (ADR-1168).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Fixed in 5a5e9c5d38 (ADR-1869). Cause: with `--capath` alone Curl judged against .NET's system store, which on Linux reads all of `/etc/ssl/certs`; curl replaces only the hashed directory and keeps its bundle file.
- Measured with curl 8.24.0 on Linux (static with OpenSSL 4.1.1, and Debian's), over TCP and HTTP/3. The built Curl gives the exit codes of Debian's curl in every case compared. It differs from the static build with no CA option, and for a proxy under the bundle's root with `--capath` alone. Without any bundle file curl ends 77 and Curl trusts the directory alone (stated in the ADR).
- Tests: 31,757 passed in the 24 test projects that reach Networking (before the last test additions), then Networking alone 6,738 passed on Windows. On Linux 6,699 passed and 2 failed, the SMTP rows of BL-7294. Not run on macOS.
- Gates: `Curl.Networking.UnitLibrary` 100% lines, 100% branches, 0 failing members.
- `-v` names `CAfile: /cacert.pem` where both measured curls name their bundle: a follow-up task of its own.
## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 8dae0f4e 0ce3428a c271975f.
- 2026-12-24: Doing -> Done. CI run 51538327836 passed
