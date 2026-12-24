---
id: BL-7244
title: Make the PSS signature message test independent of the random keys it draws
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/OpenSslSignatureFailureTests.cs, Transfer/Networking/Curl.Networking.UnitLibrary/OpenSslSignatureFailure.cs, Security/Cryptography/Curl.Cryptography.UnitLibrary/RsaPssVerification.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7244 — Make the PSS signature message test independent of the random keys it draws

## Goal

`OpenSslSignatureFailureTests.MessageOf_APssSignatureUnderOtherKeys_NamesTheFirstOrTheLastOctet` passes on every run.

## Context

It failed once on Windows on 2026-12-23 for session lane 4 (Networking tests, 1 of 6,621), with "first octet invalid" missing. The test, from BL-7223, tries
random keys until it has seen two different messages, then expects exactly those of the first and the last octet. A random key can give a third
message (the last octet is right by chance about once in 256 keys), and the loop then ends with that one. Read in the test, not reproduced.
A red run of this test stops the shift-end merge.

## Acceptance criteria

- [x] The test cannot end with another message, by using fixed keys or by waiting for the two messages it names.
- [x] The product code is unchanged, or a focused test shows why it had to change.
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Both the test and the product were wrong. An RSA signature under another key decrypts to chance bytes. About one key in 256 passes the
  check OpenSSL makes first, and OpenSSL then names a rarer error. `OpenSslSignatureFailure` knew only the common ones, so it said
  `first octet invalid` or `bad signature` for the rest, and the test could draw such a key.
- Measured with curl 8.24.0 on OpenSSL 4.1.1 and on 3.5.10 (both answer alike) against `openssl s_server` 3.5.9, with certificates whose
  signatures decrypt to a chosen block. The table is in ADR-1817, which now lists every check in OpenSSL's order.
- The product now names the first check the block fails, for PKCS #1 and PSS. `RsaPssVerification.ApplyMgf1Mask` is public for that.
- The tests use chosen blocks under a key whose public exponent is 1, one test case per check. No test draws a key until it likes the message.
- Not run end to end with Curl: its OpenSSL messages need a Linux build. The unit tests pin the measured texts.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 5ac6913d 6a71a52d efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51464245337 passed
