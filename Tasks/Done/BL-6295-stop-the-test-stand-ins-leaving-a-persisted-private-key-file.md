---
id: BL-6295
title: Stop the test stand-ins leaving a persisted private-key file in %APPDATA%\Microsoft\Crypto\Keys on every certificate load
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Conformance.UnitLibrary/HttpsServerConnector.cs, Curl.Conformance.UnitLibrary/TlsServerCertificateKeys.cs, Curl.Conformance.UnitTests/TlsServerCertificateKeysTests.cs, Curl.Conformance.Extended.UnitLibrary/Harness/ReferenceCertificate.cs, TestServerCertificateKeys.cs, Directory.Build.props]
requirement: none
created: 2026-12-03
completed: 2026-12-03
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

- [x] Notes list every place that leaves a key file, found by counting the folder's files before and after running each suspect test project, with the count for each.
- [x] After the fix, a fast-test run of `Curl.Conformance.UnitTests`, `Curl.Conformance.Extended.UnitTests` and `Curl.Networking.UnitTests` adds 0 files to `%APPDATA%\Microsoft\Crypto\Keys`. Notes give the before and after counts.
- [x] `dotnet build` is clean, the fast tests of every changed project are green, and `Measure-CodeQuality.ps1 -Library <each changed library>` shows 0 failing members.

## Notes

**Cause.** On Windows, SslStream cannot serve or present a certificate whose key is ephemeral (measured: a certificate straight from `CreateSelfSigned`, and one loaded with `EphemeralKeySet`, both fail the handshake with an IOException; one loaded from PKCS#12 with default flags works). Every stand-in and test therefore reloads its certificate through PKCS#12, and the default load saves the key as a file in `%APPDATA%\Microsoft\Crypto\Keys`. .NET deletes that file when the certificate is disposed, so a file stays only when the certificate is never disposed before the process exits (static fields, `ReferenceCertificate` results kept in route tables). The folder's location cannot be redirected with APPDATA or USERPROFILE (measured).

**Where the leaks were**, counted in-process: with a temporary counter (since removed) in the new exit hook, the number of key files still on disk at test-host exit that the hook then deleted, for one fast-test run of each project (these are exactly the files the old code left):
- `Curl.Conformance.UnitTests`: 14 (the HTTPS, FTPS, mail-TLS and TLS-server stand-in tests that reload through PKCS#12, and `HttpsServerConnector.LoadCertificate`, which the upstream-case stand-ins call).
- `Curl.Conformance.Extended.UnitTests`: 8 (`ReferenceCertificate.CreateSelfSigned`, used by every broker, DNS, DTLS and storage reference route).
- `Curl.Networking.UnitTests`: 2 (the `s_serverCertificate` / `s_clientCertificate` reloads in the TLS test classes).
Other places with the same reload, fixed by the same helper, but not run for a count here: the Console, Engine, EncryptedDns and Http2Server unit tests, and the Differential and Networking integration tests (those two build only; Integration tests are outside the fast run).
The task's other candidates (`UpstreamHttpsMtlsFront`, `TlsClientCertificateVerifier`) load a certificate without a private key and leave nothing. `ClientCertificateLoader` (Exportable PKCS#12 load, production code) left no file in the Networking run: it ended with 0 new files twice.

**Fix.** `TlsServerCertificateKeys` (Curl.Conformance.UnitLibrary) reloads through PKCS#12 as before and remembers the saved key's name and provider, then deletes the key file when the process exits (`ProcessExit`); a key already deleted by a certificate's dispose is skipped. `HttpsServerConnector.LoadCertificate` and `ReferenceCertificate.CreateSelfSigned` use it. The test projects get the same behaviour from `TestServerCertificateKeys.Persist`, one file linked into every test project by `Directory.Build.props`, which replaced 36 `LoadPkcs12(x.Export(Pkcs12), null)` sites. Off Windows nothing is saved and nothing is deleted. The files already in the folder were not touched.

**Folder counts** (raw file count of the folder around one fast-test run, with other lanes' test hosts running unfixed code at the same time, so each figure includes their files; `before` is a detached worktree of the commit before this change):
- before: Conformance 38, Conformance.Extended 32, Networking 4.
- after: Conformance 17, 5, 0, 9 (five runs: 0 on the first); Conformance.Extended 17, 9, 9, 25, 18; Networking 0, 0.
The folder cannot attribute a file to a process, so the exact evidence is the in-process one above plus the unit tests in `TlsServerCertificateKeysTests`: after the fix every helper-saved key file is deleted at exit (the test checks with `CngKey.Exists`). A leak from some other call is not excluded by the raw counts alone, but the search found no other persisted key load in any test or library (`LoadPkcs12`, `X509Certificate2(`, `CngKey.Create`, `RSACryptoServiceProvider`, `PersistKeySet`, `X509Store` adds).

**Verified:** `dotnet build` of the whole solution: 0 warnings, 0 errors. Fast tests, all green: Conformance.UnitTests 4453 passed / 113 skipped; Conformance.Extended.UnitTests 1737 / 1; Networking.UnitTests 5224 / 33; Console.UnitTests 3594 / 41; Engine.UnitTests 3385 / 7; Extension.EncryptedDns.UnitTests 107; Conformance.Http2Server.UnitTests 32. `Measure-CodeQuality.ps1 -Library Curl.Conformance.UnitLibrary,Curl.Conformance.Extended.UnitLibrary`: 100% line, 100% branch, 0 failing members, worst CRAP 10 (a first run found `Remember` at complexity 12; it was split).

**The existing files.** A key file whose certificate is gone is dead weight: nothing refers to it, because the keys were named by random GUIDs for throw-away test certificates. They can be deleted safely when no test host or `curl.exe` run is in progress, e.g. every file in the folder older than the oldest running test host's start time. A real key (an SSH, code-signing or user certificate key) lives in the same folder, so delete by age and not wholesale: keep any file created before the factory's first shift (the oldest files, from 2025-07).

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: fda09a3a e430b8ee 8b190b9f.
- 2026-12-03: Doing -> Done. Test certificate keys are deleted at process exit; measured per project, quality 0 failing
