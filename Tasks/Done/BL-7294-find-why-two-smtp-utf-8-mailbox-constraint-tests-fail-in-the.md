---
id: BL-7294
title: Find why two SMTP UTF-8 mailbox constraint tests fail in the .NET SDK container on Linux
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitTests/ServerCertificateVerificationTests.NameConstraints.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7294 — Find why two SMTP UTF-8 mailbox constraint tests fail in the .NET SDK container on Linux

## Goal

The two rows of `FindViolation_OpenSslBuildSmtpUtf8MailboxUnderTheLongestConstraint_IsCompared` pass in the .NET SDK container as they do on CI.

## Context

Measured by session lane 3 on 2026-12-23 in `mcr.microsoft.com/dotnet/sdk:10.0` (Ubuntu 24.04.5, OpenSSL 3.0.13): both rows fail every time, with `LANG=C.UTF-8` and without, so the locale is not the cause. The test's own `X509Chain.Build` throws `MapOpenSsl30Code reported unhandled error code '1'`, which the product catches (`CertificateChainBuild`, ADR-1446) and the test does not. CI's Ubuntu job passes them; its OpenSSL version was not looked up. The five tests on internationalised names that also failed there fail only without a UTF-8 locale.

## Acceptance criteria

- [x] The cause of the difference from CI is written down, and the two rows pass in that container.
- [x] If the product answers differently from curl on that OpenSSL version, it is fixed with a focused test; if not, the test builds its chain as the product does.

## Notes

Cause: the OpenSSL versions differ. Measured with `openssl verify` on 2026-12-24, for an SMTP UTF-8 mailbox under an e-mail constraint of 255 bytes:

| OpenSSL | Permitted | Excluded |
| --- | --- | --- |
| 3.0.13 (the SDK container) | error 1 | error 1 |
| 3.5.9, 3.6.5, 4.1.1 | error 47 | accepted |

A constraint of 254 bytes is compared by all of them, and one of 256 bytes is error 1 in all of them. CI's runner image, `ubuntu-26.04`, lists
OpenSSL 3.5.5, which was not run here. On error 1, .NET's chain build throws, which the product catches (ADR-1446) and the test did not.

The product is unchanged. In the 3.0.13 container the built Curl gives verify result 1 and exit 60 for both kinds, as `openssl s_client` there
answers 1. A curl on OpenSSL 3.0.13 was not available to compare with. The test now builds its chain as the product does and accepts either
answer from the platform's chain, and it pins error 47 on Curl's own comparison, which does not depend on the platform.

Networking unit tests: 7,202 passed and none failed in that container, 7,239 passed and none failed on Windows.

The seven tests another lane saw fail on Linux: on commit a9b7f1a70a, with `LANG=C.UTF-8`, all Networking unit tests pass in the container (7,378
passed, none failed), these seven among them. Without a locale the two rows of this task pass, and the five Unicode host name tests fail (BL-7350).

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 78c8fe67 f0bab5a6.
- 2026-12-24: Doing -> Done. CI run 51662325923 passed
