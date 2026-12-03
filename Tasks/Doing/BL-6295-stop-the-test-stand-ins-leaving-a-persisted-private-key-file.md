---
id: BL-6295
title: Stop the test stand-ins leaving a persisted private-key file in %APPDATA%\Microsoft\Crypto\Keys on every certificate load
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Conformance.UnitLibrary/HttpsServerConnector.cs, Curl.Conformance.UnitLibrary/UpstreamHttpsMtlsFront.cs, Curl.Conformance.UnitLibrary/TlsClientCertificateVerifier.cs, Curl.Conformance.Extended.UnitLibrary/Harness/ReferenceCertificate.cs]
requirement: none
created: 2026-12-03
completed:
---
# BL-6295 — Stop the test stand-ins leaving a persisted private-key file in %APPDATA%\Microsoft\Crypto\Keys on every certificate load

## Goal

Running the fast tests on Windows leaves no new files in `%APPDATA%\Microsoft\Crypto\Keys`, and none in
the machine-key folders.

## Context

BL-6294's lane found about 156,600 files in `%APPDATA%\Microsoft\Crypto\Keys` on the factory machine on
2026-12-03. The conformance HTTPS stand-ins, and likely other test code, load a certificate with its
private key from PKCS#12 or PEM, and Windows CNG/CAPI saves the key as a file.

A key is only temporary when it is loaded with `X509KeyStorageFlags.EphemeralKeySet`, or with
`X509CertificateLoader.LoadPkcs12(..., X509KeyStorageFlags.EphemeralKeySet)`. On Windows, an
ephemeral key set does not work with SslStream server certificates. Handle that case by deleting the
key when the certificate is disposed, or by loading the certificate once per process and reusing
it. Look at how each stand-in uses its certificate.

Candidates, by grep:

- `Curl.Conformance.UnitLibrary/HttpsServerConnector.cs`
- `UpstreamHttpsMtlsFront.cs`
- `TlsClientCertificateVerifier.cs`
- `Curl.Conformance.Extended.UnitLibrary/Harness/ReferenceCertificate.cs`

Also check the test projects that build certificates with `CertificateRequest` and call
`CopyWithPrivateKey` or `Export`/`Import` (Networking, Tls, Ssh, Quic). The bloated key folder may also
explain slow or failing `X509Chain.Build` and the SslStream flakes seen today (see BL-6275 and the
xmpps case in `Curl.Conformance.Extended`).

Do not delete the existing files from the machine in this task. Measure the count before and after a
test run instead. The fix has to stop new files appearing.

## Acceptance criteria

- [ ] Notes list every place that leaves a key file, found by counting the folder's files before and after running each suspect test project, with the count for each.
- [ ] After the fix, a fast-test run of `Curl.Conformance.UnitTests`, `Curl.Conformance.Extended.UnitTests` and `Curl.Networking.UnitTests` adds 0 files to `%APPDATA%\Microsoft\Crypto\Keys`. Notes give the before and after counts.
- [ ] `dotnet build` is clean, the fast tests of every changed project are green, and `Measure-CodeQuality.ps1 -Library <each changed library>` shows 0 failing members.

## Notes

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: fda09a3a e430b8ee 8b190b9f.
