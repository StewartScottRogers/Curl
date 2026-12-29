---
id: BL-7586
title: Leave no key files behind on Windows after a test run
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Conformance/Harness/Curl.Conformance.UnitLibrary/TlsServerCertificateKeys.cs, Conformance/Harness/Curl.Conformance.UnitTests/TlsServerCertificateKeysTests.cs, Conformance/Extended/Curl.Conformance.Extended.UnitTests/Harness/ReferenceCertificateTests.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientRouting.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsConnection.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ConnectionStream.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SchannelReceivedAlertStatuses.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SchannelCredentialHandlePeers.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls13ClientHandshake.cs]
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
- [x] A transfer of the built Curl with a client certificate from a PKCS#12 and from a PEM file is measured the same way: it leaves no key file, on success, on a refused import and on a failed handshake. curl 8.24.0's own count is noted beside it.
- [x] Those tests, and Curl if it does it too, leave no file: keys stay in memory where Windows allows it, and are deleted on dispose where it does not.
- [x] Existing key files are not touched: they may hold the user's own keys. Notes give the counts only.
- [x] No Windows certificate store is changed.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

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

**Product part: finished on lane 6, held back.** It is not on `work/dark-factory`. The hand-built client, which now presents a client
certificate from a file, does not follow the TLS versions and cipher suites an administrator has turned off in Windows, as `SslStream`
does. The coordinator decided on 2026-12-29 that it waits for a task of its own that closes that, BL-7590, and goes in together with it. ADR-2034 has the decision.

*The tests fail when the change is undone:* 13 tests when the key is stored again (`EphemeralKeySet` taken out), and at least 10 when
`SslStream` presents the certificate again. The GitHub check of the finished part passed (run 52484267374, same tree).

*Key files, one process per case, counted by name every 20 ms while the transfer was open, 3 to 5 runs each:*

| Case | Before | After |
|---|---|---|
| PKCS#12 with an RSA, EC or DSA key, TLS 1.2 and 1.3 | 1 in every run | 0 |
| PKCS#12 with a chain, with two keys, or with the key of another certificate | 1 in every run | 0 |
| `--proxy-cert`; HTTP/3 with PKCS#12 | 1 in every run | 0 |
| HTTP/3 with PEM | 1 in every run | 0 |
| Wrong passphrase; PEM file over TCP, which the Schannel build refuses | 0 | 0 |

One run of the `--proxy-cert` and HTTP/3 PKCS#12 cases also saw files of other processes; the counts above are from the repeat. After Curl
had ended normally no file was left, before or after: on success, on a refused import and on a failed handshake (10 runs per case).
LibreSSL curl 8.24.0 left none either and, like Windows' own curl 8.23.0, had none while a transfer was open. The five files a run of
`Curl.Networking.UnitTests` left are gone: 0.

*Compared before, after and with curl 8.24.0 Schannel (`-v`, exit code, text):* success with RSA and EC, HTTP/2, a server that does not
ask, refuses, or asks after the request, two connections and one kept, untrusted server, wrong name, right and wrong pin, `--cacert`,
wrong passphrase, `--proxy-cert`, each over TLS 1.2 and 1.3 where it applies. Exit codes are the same before and after. The texts that differ
are listed in ADR-2034. curl 8.24.0 ends with exit 35 in most cases where the server asks for the certificate, so there only before and
after can be compared.

*Server certificate checks:* both clients read the same chain policy and judge with the same code. **Not measured: a revoked certificate
that the Windows store trusts**, because that needs a changed store or a public server. A revoked certificate under `--cacert`, with its CRL
served on this computer, is refused with exit 60 by both builds and by curl 8.24.0; `--cacert` used the hand-built client before too, so
this does not show the change of client.

*Checks before the last rebase:* build without warnings, 72,492 fast tests passed, 24 Integration tests of `Curl.Networking` passed and 2 skipped.
`Measure-CodeQuality`: no member of a changed file is outside a gate; the 10 members of `Curl.Networking` and 4 of `Curl.Tls` it lists on this
computer are in files this task does not change.

No existing key file was opened, moved or deleted, and no certificate store was changed.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 72f6740b d5f1fd50 e56c4937 474f3085 da163af9 c271975f efc6e1b7.
