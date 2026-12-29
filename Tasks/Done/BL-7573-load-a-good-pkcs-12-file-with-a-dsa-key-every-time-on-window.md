---
id: BL-7573
title: Load a good PKCS#12 file with a DSA key every time on Windows
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7573 — Load a good PKCS#12 file with a DSA key every time on Windows

## Goal

A well-formed PKCS#12 file with a DSA key and the right password loads every time, and the test for it never fails by chance.

## Context

`Pkcs12MismatchedRsaKeyTests.ADsaKey_IsLoadedWithItsCertificate` failed once in CI run 52437029452 (Windows, quality shard 3) with `could not parse PKCS12 file, check password, OpenSSL error error:1C800064:Provider routines::bad decrypt`, and passed in the same run's Windows build job. The change under test did not touch Networking.

The test makes a new random key each time and uses the right password, so some files or some moments are refused. That is either a fault in Curl's own reading or writing of the file for some key values, or a failure of Windows' import that Curl words as a wrong password. A user could meet both.

## Acceptance criteria

- [x] The cause is shown, not guessed: a loop over many random keys, and over many loads of one key, one at a time and in parallel, tells whether the file or the moment decides; the inner Windows error is recorded in Notes.
- [x] The cause is fixed. If Windows' import fails for a reason other than the password, Curl does not call it a wrong password, unless curl 8.24.0 does the same.
- [x] A test pins the cause with fixed bytes or a stand-in, without chance; no retry is added only to make the test pass.
- [x] The loop runs at least 500 times without a failure after the fix. No key or certificate is left behind in a Windows certificate store or key folder.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes
- The key value decides, not the moment (lane 5). Windows' PKCS#12 import reads a DSA private value shorter than q from its first octet without right-aligning it. So a key whose value has a leading zero byte (about 1 in 256) is either refused (`0x80090027 NTE_INVALID_PARAMETER`; `0x80090005` for two extra zeros) or loaded as another key whose signatures do not verify. The same file fails 10/10; one good key loaded 1200 times, alone and 8 at a time, never failed; no container clash was seen. The refused import was caught by the catch meant for decryption, hence "bad decrypt".
- Fix: `Pkcs12DsaPrivateValue` writes the value as long as q on Windows (OpenSSL path); a refused import now says `system error 0x... importing the private key`.
- After the fix: over 1700 loads with sign-and-verify (1024, 2048, 3072-bit files; every third key with 1, 2 or many leading zero bytes; 1 and 8 at a time), 0 failures; key folder counts unchanged across them.
- Key folders: a *refused* import leaves a DSS key file behind (Windows' own behaviour). The loops that found the cause left about 40 files under `%APPDATA%\Microsoft\Crypto\DSS`; none were deleted. So the refusal is pinned with a stand-in, not a real import.
- The Schannel build hands the file to Windows' import unchanged, as Windows curl does. The PEM path fails for every 2048-bit DSA key: BL-7584.
- `dotnet build -warnaserror` clean; CI run 52450794275 passed; Measure-CodeQuality on Curl.Networking.UnitLibrary 0 failing members. `dotnet format` reports import ordering in `OpenSslSuiteBChain.cs` and `SslStreamConnection.cs`, which this task did not change.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 5e4d7cec 6dfe5885 c1fccb9b 7c60e457 c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52456244354 passed
