---
id: BL-7352
title: Refuse a PKCS#12 file whose encrypted key is broken with exit 58 instead of a crash or exit 2
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-25
---
# BL-7352 — Refuse a PKCS#12 file whose encrypted key is broken with exit 58 instead of a crash or exit 2

## Goal

A `--cert-type P12` file whose MAC is right and whose encrypted key is empty, cut short or altered ends with exit 58 on every platform, over TCP as over HTTP/3.

## Context

Measured by session lane 4 on 2026-12-24 beside BL-7316 (ADR-1932), over TCP, with files made for the purpose: a right MAC, a certificate, and a key bag under PBES2 with AES-256-CBC whose ciphertext was replaced.

| Ciphertext of the key | curl 8.24.0 (LibreSSL on Windows, OpenSSL on Linux) | Curl on Windows | Curl on Linux |
| --- | --- | --- | --- |
| Empty | exit 58, `wrong final block length` | exit 2, `inputCount ('0') must be a non-negative and non-zero value` | the same exit 2 |
| 17 bytes | exit 58, `wrong final block length` | exit 2, `TransformBlock may only process bytes in block sized increments` | the same exit 2 |
| 16 zero bytes | exit 58, `bad decrypt` | the process ends with 0xC0000005 | exit 58 |
| 16 random or 32 zero bytes | exit 58, `bad decrypt` (measured on Windows alone) | the process ends with 0xC0000005 | not measured |
| 1232 random bytes | exit 58, `bad decrypt` | exit 58 | exit 58 |

The crash is in Windows' own `PFXImportCertStore`, which `X509CertificateLoader` calls; the `curl.exe` in Windows, which uses Schannel, ends the same way. The exit 2 is probably an exception that is not a `CryptographicException`, the only kind `ClientCertificateLoader` catches there; that is read from the code, not traced. Over HTTP/3 on Windows all of these exit 58 since BL-7316, because `LoadPkcs12DecryptedByHand` decrypts the file first.

## Acceptance criteria

- [x] Unit tests pin exit 58 for each row, for the Schannel and the OpenSSL reader.
- [x] The built Curl exits 58 for each row on Windows and Linux.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Done by session lane 4 in commit 9889373ea3; decision in ADR-1933.

- **Cause, traced.** `X509CertificateLoader` decrypts the keys itself and hands a key that fails, still encrypted, to Windows' `PFXImportCertStore`, which the crash's stack names. An empty or partial-block ciphertext throws `ArgumentException`, which `ClientCertificateLoader` did not catch: exit 2.
- **Fix.** `Pkcs12Decryption` decrypts every safe and key and checks that each key is a `PrivateKeyInfo`; the base class library gets only that copy.
- **Measured before**, with 529 files made for the purpose, the built Curl run as a child process: four files ended it on Windows (16 random bytes under AES, 8 zero bytes under triple DES, each with an RSA and an EC certificate), and eight broken ones gave exit 2, on Linux too. The 16 and 32 zero bytes of the table gave exit 58 with this run's files: whether a file crashes depends on what its bytes decrypt to.
- **Measured after**, on Windows and Linux: every row of the table is exit 58, no file ends the process, and no file Windows took before is refused. 726 further files (random ciphertexts, without a MAC, in nested bags, altered keys and certificates) and the 308 broken files as `--proxy-cert` on both, and over HTTP/3 on Windows, end no process and give no exit 2. In three of four runs a few files timed out while the computer was busy, others each time; those of two runs, repeated alone three times, all gave exit 0. `curl.exe` of Windows (8.23.0, Schannel) ends on the same four files. curl 8.24.0 refuses each row of the table with exit 58 too, on both systems.
- **Other ways into the import, by reading the code.** The product calls `LoadPkcs12*` only in `ClientCertificateLoader`: the decrypted copy, the MAC and certificate reads with `IgnorePrivateKeys`, and `Reimport`, which reads back what .NET has just exported from a loaded key. `--proxy-cert`, `CURLOPT_SSLCERT_BLOB` and HTTP/3 use the same loader. `--key` and PEM or DER certificates reach only `Reimport`. A `--cert` that names a Windows store entry, `--ca-native` and `--ssl-auto-client-cert` read the store and import no file.
- **Seen to fail without the fix:** 17 of the then 39 cases of `Pkcs12BrokenKeyTests`, on Linux in a container with the old library. They were not run against the old library on Windows, since that would run the import inside a test host; the child-process runs show the crash there. The other 22 passed there. The cases with 1232 random bytes and without a key were added later and were not run against the old library.
- **Test changed because of the fix.** `ClientCertificateChainTests` wrote the intermediate with its own key, so its file held two keys, of which curl uses the first (measured); it now writes the intermediate without one. Two tests of `Pkcs12Pbmac1Tests` tried a wrong passphrase on a random file; about one such file in 256 decrypts to bytes that are no safe and is `wrong tag` instead of `bad decrypt`. That failed once here (`expected: ...1C800064:Provider routines::bad decrypt`, `actual: ...068000A8:asn1 encoding routines::wrong tag`, in `ASafeThatThePassphraseOfTheMacDoesNotOpen_IsNotDecrypted`); the tests now pick a file whose padding tells.
- **Also fixed, measured:** a file under PKCS#12's RC4 schemes loads on Windows, and on Linux a file with two keys uses the first one's certificate, as curl does.
- **Kept on purpose:** files that Windows' import takes today and `curl.exe` of Windows refuses. They, and the other differences found, are BL-7372 to BL-7378.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: ccd94aa3 b3ab1389 c271975f.
- 2026-12-25: Doing -> Done. CI run 51748380252 passed
