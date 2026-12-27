---
id: BL-7296
title: Name the bundle file curl names in the -v CAfile line of the OpenSSL build
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: []
requirement: none
created: 2026-12-24
completed: 2026-12-25
---
# BL-7296 — Name the bundle file curl names in the -v CAfile line of the OpenSSL build

## Goal

On the OpenSSL build `-v` names in its `CAfile:` line the bundle file that is trusted.

## Context

Measured by session lane 3 on 2026-12-24 beside BL-7263 on Linux: without `--cacert`, curl 8.24.0 (a static build with OpenSSL 4.1.1, and Debian's with OpenSSL 3.6.5) names `/etc/ssl/certs/ca-certificates.crt`, and Curl names `/cacert.pem` (`SslStreamTlsProvider.OpenSslDefaultCaCertificateFile`), a name taken from an older reference build. The path is set when curl is built, so other builds may name another; Curl looks for its bundle in `ServerCertificateVerification.DefaultCaBundleCandidates`.

## Acceptance criteria

- [x] With a bundle file found, `-v` names that file, over TCP and HTTP/3, pinned by unit tests.
- [x] What is named when none is found is decided and written in the ADR or `Internals.md`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- 2026-12-25, session lane 7. Measured curl 8.24.0 (OpenSSL 4.1.1 image): `CAfile: /etc/ssl/certs/ca-certificates.crt`, `CApath: /etc/ssl/certs`; with `--capath /tmp` the CAfile line stays. Curl on Linux now writes the same lines.
- `SslStreamTlsProvider.NamedCaBundle`: the first of `ServerCertificateVerification.ConfigureCaBundleCandidates` that exists, the first of all when none does (decided; in `Internals.md` and ADR-0085, amended). All three trust reporters (SslStream, hand-built, QUIC) use it.
- Windows: Networking 7613 passed, Conformance 4716, Console 4024, 0 failed; gate Networking 100/100, 3325 members, 0 failing. `dotnet format` on the library reports 4 whitespace/final-newline errors in files not changed here; the tests project is clean.
- Linux (`mcr.microsoft.com/dotnet/sdk:10.0`): Networking 7571 passed, 5 failed, 76 skipped. The same 5 fail with this change left out (punycode/IDN host tests), so they are not from it.
- Commit db8dee3f8e. BL-7386 files the five container failures. After the push: Conformance 4716 and Console 4024 passed, 0 failed.

## Log

- 2026-12-24: Created.
- 2026-12-25: Backlog -> Doing. Criteria at claim: b4c9c2a6 88d05211 c271975f.
- 2026-12-25: Doing -> Done. CI run 51765725914 passed
