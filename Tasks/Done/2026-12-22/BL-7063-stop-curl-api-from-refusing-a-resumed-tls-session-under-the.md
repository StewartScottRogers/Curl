---
id: BL-7063
title: Stop Curl.Api from refusing a resumed TLS session under the certificate-check extensions
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Api/Curl.Api.UnitTests, Transfer/Engine/Curl.Engine.UnitLibrary/Curl.Engine.UnitLibrary.csproj]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7063 — Stop Curl.Api from refusing a resumed TLS session under the certificate-check extensions

## Goal

A transfer through `Curl.Api` that asks for a certificate-check extension is not refused merely because its TLS session was resumed and so carried no certificate chain.

## Context

Found while fixing BL-6982 (ADR-1682): every TLS connect is now checked, even with an empty chain, and the console turns session resumption off where that matters. `Curl.Api` keeps resumption on, so a valid server may be refused on its second connection. Read from the code, not reproduced: confirm it first. Narrow `touches` once the place is known.

## Acceptance criteria

- [x] A test makes two connections with a check on and resumption possible, and both pass for a valid chain and both fail for an invalid one.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: Done in the session lane, commit ee989f6af9 (tests, one `InternalsVisibleTo`, a correction to ADR-1690). No product code changed:
  BL-7088 (4a53af5d35, ADR-1703) had fixed it, by setting `ResumesOnlyFtpControlSession` in `ManagedCurlEngine.CreateTransports`.
  - `CertificateCheckSessionResumptionTests`: two requests of one `CurlClient` on the real engine, over an in-memory TLS 1.3 server that
    sends tickets. Accepted chain: both pass. Refused chain: both fail. No check: the second connection resumes.
  - With BL-7088's line taken out, the three tests with a check fail; the valid server's second request ends in
    "the server sent no certificate", the defect this task describes.
  - The tests' handles share a TLS session cache (`CURL_LOCK_DATA_SSL_SESSION`), because a client's requests otherwise each start
    with an empty one. The check here is a stand-in; `--dane`, `--require-sct` and `--mldsa-verify` were not run through Curl.Api.
  - Whether `SslStream`, which carried these transfers before BL-7088, ever reported no certificate on resuming was not measured.
  - Fast tests: Curl.Api 1146 passed. Quality gate on Curl.Engine: 0 failing members.
- 2026-12-22: CI run 51196836854 (93d56d56b8): Build and test passed on Windows and Linux, and Quality gates (windows-latest) passed. macOS had not finished yet.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: db664686 c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. Fixed and pushed; CI run 51196836854 (93d56d56b8) passed the build, fast tests and quality gates on Windows and the build and fast tests on Linux.
