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
completed:
---
# BL-7573 — Load a good PKCS#12 file with a DSA key every time on Windows

## Goal

A well-formed PKCS#12 file with a DSA key and the right password loads every time, and the test for it never fails by chance.

## Context

`Pkcs12MismatchedRsaKeyTests.ADsaKey_IsLoadedWithItsCertificate` failed once in CI run 52437029452 (Windows, quality shard 3) with `could not parse PKCS12 file, check password, OpenSSL error error:1C800064:Provider routines::bad decrypt`, and passed in the same run's Windows build job. The change under test did not touch Networking.

The test makes a new random key each time and uses the right password, so some files or some moments are refused. That is either a fault in Curl's own reading or writing of the file for some key values, or a failure of Windows' import that Curl words as a wrong password. A user could meet both.

## Acceptance criteria

- [ ] The cause is shown, not guessed: a loop over many random keys, and over many loads of one key, one at a time and in parallel, tells whether the file or the moment decides; the inner Windows error is recorded in Notes.
- [ ] The cause is fixed. If Windows' import fails for a reason other than the password, Curl does not call it a wrong password, unless curl 8.24.0 does the same.
- [ ] A test pins the cause with fixed bytes or a stand-in, without chance; no retry is added only to make the test pass.
- [ ] The loop runs at least 500 times without a failure after the fix. No key or certificate is left behind in a Windows certificate store or key folder.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 5e4d7cec 6dfe5885 c1fccb9b 7c60e457 c271975f efc6e1b7.
