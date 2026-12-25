---
id: BL-7064
title: Add the issuers found in --cacert to a single-certificate --cert chain on the OpenSSL build
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7064 — Add the issuers found in --cacert to a single-certificate --cert chain on the OpenSSL build

## Goal

With a `--cert` file holding one certificate, the OpenSSL build also sends the issuers it finds in `--cacert`, as curl 8.24.0 does.

## Context

Found while fixing BL-6974 (ADR-1676). Measured on Linux with curl 8.24.0: when `--cacert` holds the intermediate, curl completes the client chain and exits 0; Curl sends the leaf alone and exits 56 (TLS 1.3) or 35 (TLS 1.2). Also measured there: a PEM whose second certificate is malformed gives a different exit 58 text; match it in the same change.

## Acceptance criteria

- [x] A client certificate issued by an intermediate that is only in `--cacert` is sent with that intermediate, pinned by a unit test in `Curl.Networking.UnitTests`.
- [x] A `--cert` PEM with a malformed second certificate prints curl 8.24.0's exit 58 text.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22 (lane 2): commit "feat(tls): BL-7064 send a lone --cert certificate with its issuer from --cacert", ADR-1735.
  - Cause: the loader kept what .NET had read before a malformed PEM block, and nothing looked in the trust anchors for the issuer.
  - Measured on Linux: 43 cases through curl 8.24.0 (OpenSSL 4.1.1) and a self-contained Linux publish of Curl gave the same stderr,
    exit code and certificates sent: the issuer over TLS 1.2 and 1.3, `--capath`, `-k`, weak, expired and non-CA issuers, malformed blocks.
  - Known differences: damage inside a well-framed certificate (ADR-1735), and the issuer from the default trust store (BL-7118).
    HTTP/3 was not measured.
  - Tested on Windows: Networking 6310, Console 3895, Conformance 4710 and Networking's Integration tests 19 passed (one earlier Conformance run ended after 3246 tests with exit 1 and no failing test named; cause not found, the repeat ran them all). The unit tests were not run on Linux.
  - Gates: every changed member is inside; the box waits for CI's quality job, because three members this task did not touch show short of
    coverage when only those projects run (named in BL-7074's notes).
  - Also fixed: BL-7074's `ClientCertificateSecurityLevelTests` shared RSA objects between parallel tests and failed now and then.
## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 827eb481 870fc655 c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
