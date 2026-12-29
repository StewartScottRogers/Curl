---
id: BL-7586
title: Leave no key files behind on Windows after a test run
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Conformance/Harness/Curl.Conformance.UnitLibrary/TlsServerCertificateKeys.cs, Conformance/Harness/Curl.Conformance.UnitTests/TlsServerCertificateKeysTests.cs, Conformance/Extended/Curl.Conformance.Extended.UnitTests/Harness/ReferenceCertificateTests.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientRouting.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs]
requirement: none
created: 2026-12-28
completed:
---
# BL-7586 — Leave no key files behind on Windows after a test run

## Goal

A full test run on Windows adds no file to the user's private key folders, and Curl itself leaves none after a transfer with a client certificate.

## Context

Lane 5 counted during BL-7573 on the development computer: `%APPDATA%\Microsoft\Crypto\Keys` holds 189,815 files, `RSA` 1,378 and `DSS` 622, and they grow while test runs go. Loading a PKCS#12 file into a persisted key and not deleting it leaves one file each time. If Curl itself does that, each transfer with a client certificate leaves a private key on the user's disk.

## Acceptance criteria

- [x] The test classes that add key files are named, measured by counting the folders before and after each test project.
- [ ] A transfer of the built Curl with a client certificate from a PKCS#12 and from a PEM file is measured the same way: it leaves no key file, on success, on a refused import and on a failed handshake. curl 8.24.0's own count is noted beside it.
- [ ] Those tests, and Curl if it does it too, leave no file: keys stay in memory where Windows allows it, and are deleted on dispose where it does not.
- [ ] Existing key files are not touched: they may hold the user's own keys. Notes give the counts only.
- [ ] No Windows certificate store is changed.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

**Which tests leave files**, counted by file name before and after each of the 34 unit test projects that make a key or a
certificate, and repeated for those with a new name. Other lanes ran tests at the same time, so a single count can hold their files.

- `Curl.Conformance.Extended.UnitTests`: 9 to 18 a run. The creation times fall in the storage transfer cases
  (`StorageTransferTarget.Certificate`) and in classes that hold a certificate in a static field, such as `GcsV4SigningCases` and
  `Amqp1ConnectionCases`: certificates no test disposes. `TlsServerCertificateKeys` deletes their keys when the process exits, but
  the runner seems to end the test process before that is done.
- `Curl.Conformance.UnitTests`: 1 to 9 a run, with other lanes' files among them; one was made in `test4001`, the same way.
- `Curl.Networking.UnitTests`: exactly 5 a run (3 `Keys`, 1 `RSA`, 1 `DSS`), and Curl itself leaves them, not the tests:
  `Pkcs12UnusableFileTests`, `Pkcs12KeylessCertificateTests`, `Pkcs12BrokenKeyTests`, `Pkcs12MismatchedRsaKeyTests` and
  `LibreSslClientCertificateKeyTypeTests` load a PKCS#12 file with a key that belongs to no certificate in it. Windows saves that key
  and nothing deletes it.
- The other 31 left none that a repeat or an idle count did not explain. The Integration tests of `Curl.Networking` and
  `Curl.Console` left none.

**Test part, commit 1771a9b40a**: `AssemblyCleanup` in both conformance test projects deletes the keys after the last test, before the
runner ends the process. After it: Extended 0, 0, 0, 0; Conformance 0, 2, 0, 0 and, one test at a time, 0 (another run at that time saw
26 files made during tests without TLS, so by other processes). 72,420 fast tests passed in 118 projects; `Curl.Conformance.UnitLibrary` is
at 100% line and branch, worst CRAP 10, 0 failing members; GitHub's CI run 52471521579 passed on the same files.

**Product part, still open**: the five files above, and the key file Curl keeps on disk while a transfer with a client certificate runs.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 72f6740b d5f1fd50 e56c4937 474f3085 da163af9 c271975f efc6e1b7.
