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
completed: 2026-12-28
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

- [x] Every test and test helper that makes Windows store a certificate is found, not only the two named in `touches`.
- [x] A full run of the fast tests on Windows leaves the number of certificates in `CurrentUser` `CA`, `Root` and `My` unchanged, counted before and after by reading only.
- [x] `SslStreamTlsProviderPeerCertificatesIntegrationTests` neither adds nor removes a store certificate, and passes on Windows; it fails there today with "Access is denied" on the removal.
- [x] A build check or a test fails when a new test hands an intermediate to `SslStreamCertificateContext.Create` on Windows.
- [x] What each changed test checks is still checked.
- [x] Whether the product itself ever stores a certificate on Windows is answered in the notes, compared with curl 8.24.0.
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Three tests stored an intermediate: `ClientCertificateAlertVerifyResultTests`, `ClientCertificateRequiredAlertTests` and `SslStreamTlsProviderPeerCertificatesIntegrationTests`. They now use `InMemoryTls12TestServer` (was `ResumingTls12TestServer`), so they changed files beyond `touches`. No other committed source hands `SslStreamCertificateContext.Create` a certificate, opens a store to write, or imports into one. The other names in the store (`ML-DSA Recipe`, `Transparency Test`, `Test Root`, `mid` and more) match no committed code; they are likely from measurement scripts of earlier runs (not verified).
- The guard is the `VerifyNoCertificateStoreWrite` target in `Directory.Build.props`. It reads source text, so it does not see a store write made by a PowerShell script or a throwaway probe outside the projects.
- Stores counted read-only around a build of the whole solution and the whole fast run (2026-12-27 22:35 to 22:48): CurrentUser CA 8420, Root 69, My 19 and LocalMachine CA 6, Root 66, My 1, before and after.
- The product: Curl opens certificate stores read-only and never adds to one (`git grep`). .NET does it for us in one narrow case: for a client certificate `SslStream` calls `SslStreamCertificateContext.Create(certificate, null)`, whose Windows constructor adds intermediates to the CA store when it found them (for example by AIA download) but cannot rebuild the chain without downloading (read in dotnet/runtime release/10.0, not measured). curl 8.24.0's Schannel build adds certificates only to a memory store and imports PKCS#12 with `PKCS12_NO_PERSIST_KEY` (read in `lib/vtls/schannel*.c`).
## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: e9f318ff bc9fc19a 5ad3f166 48070175 beb3b828 621bbcc3 5b435bc9.
- 2026-12-28: Doing -> Done. CI run 52239115230 passed
