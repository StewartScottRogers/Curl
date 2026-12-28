---
id: BL-7521
title: Stop the tests from leaving certificates in the Windows store of the user
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/ClientCertificateAlertVerifyResultTests.cs, Transfer/Networking/Curl.Networking.UnitTests/ClientCertificateRequiredAlertTests.cs]
requirement: none
created: 2026-12-27
completed:
---
# BL-7521 — Stop the tests from leaving certificates in the Windows store of the user

## Goal

Running the tests on Windows changes no certificate store: nothing is added, and so nothing has to be removed.

## Context

Found on 2026-12-27 while reading why an Integration test failed. On the coordinator's computer the current user's `CA` store
(intermediate certificates, not trusted roots) held 8,420 certificates: 5,810 `BL6272 Intermediate`, 2,405 `STD250 Intermediate`
and about 120 of other tests (`ML-DSA Recipe`, `Transparency Test Intermediate`, `Test Root` and more). `Root` held none of them.
On Windows `SslStreamCertificateContext.Create(leaf, [intermediate])` stores the intermediate for Schannel, so each run of these
tests adds one per server. A large `CA` store may also slow down every `X509Chain.Build` on that computer (compare the 0.5 to 5.7 s
in BL-7461 and ADR-2003); this is not measured.

The certificates already there are Stewart's to remove or keep. This task does not touch them.

## Acceptance criteria

- [ ] Every test and test helper that makes Windows store a certificate is found, not only the two named in `touches`.
- [ ] A full run of the fast tests on Windows leaves the number of certificates in `CurrentUser` `CA`, `Root` and `My` unchanged, counted before and after by reading only.
- [ ] `SslStreamTlsProviderPeerCertificatesIntegrationTests` neither adds nor removes a store certificate, and passes on Windows; it fails there today with "Access is denied" on the removal.
- [ ] A build check or a test fails when a new test hands an intermediate to `SslStreamCertificateContext.Create` on Windows.
- [ ] What each changed test checks is still checked.
- [ ] Whether the product itself ever stores a certificate on Windows is answered in the notes, compared with curl 8.24.0.
- [ ] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes
## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: e9f318ff bc9fc19a 5ad3f166 48070175 beb3b828 621bbcc3 5b435bc9.
