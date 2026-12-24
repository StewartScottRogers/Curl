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
completed:
---
# BL-7294 — Find why two SMTP UTF-8 mailbox constraint tests fail in the .NET SDK container on Linux

## Goal

The two rows of `FindViolation_OpenSslBuildSmtpUtf8MailboxUnderTheLongestConstraint_IsCompared` pass in the .NET SDK container as they do on CI.

## Context

Measured by session lane 3 on 2026-12-23 in `mcr.microsoft.com/dotnet/sdk:10.0` (Ubuntu 24.04.5, OpenSSL 3.0.13): both rows fail every time, with `LANG=C.UTF-8` and without, so the locale is not the cause. The test's own `X509Chain.Build` throws `MapOpenSsl30Code reported unhandled error code '1'`, which the product catches (`CertificateChainBuild`, ADR-1446) and the test does not. CI's Ubuntu job passes them; its OpenSSL version was not looked up. The five tests on internationalised names that also failed there fail only without a UTF-8 locale.

## Acceptance criteria

- [ ] The cause of the difference from CI is written down, and the two rows pass in that container.
- [ ] If the product answers differently from curl on that OpenSSL version, it is fixed with a focused test; if not, the test builds its chain as the product does.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 78c8fe67 f0bab5a6.
