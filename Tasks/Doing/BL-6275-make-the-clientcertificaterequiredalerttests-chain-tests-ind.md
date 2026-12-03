---
id: BL-6275
title: Make the ClientCertificateRequiredAlertTests chain tests independent of the Windows certificate store
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Networking.UnitTests/ClientCertificateRequiredAlertTests.cs]
requirement: none
created: 2026-12-03
completed:
---
# BL-6275 — Make the ClientCertificateRequiredAlertTests chain tests independent of the Windows certificate store

## Goal

`JudgeCertificateOfClientCertificateRequest_IntermediateSentByTheServer_Accepts` and
`JudgeCertificateOfClientCertificateRequest_IntermediateNotSent_StillFailsAsUntrusted` in
`Curl.Networking.UnitTests/ClientCertificateRequiredAlertTests.cs` pass every time, on every machine.

## Context

On 2026-12-03 these two tests failed locally on Windows three times, across lanes working on BL-6263,
BL-6230 and others, with "An unknown chain building error occurred" from `X509Chain.Build`. They
pass on other runs. That makes `Measure-CodeQuality.ps1` abort its own test run, so lanes fell back
to `-SkipTestRun`.

The tests came from BL-6210 and BL-6268. They build a chain through the machine's chain engine, so
the result depends on the Windows certificate store and its caches. Build the chain with
`X509ChainPolicy.TrustMode = CustomRootTrust`, the test's own root in `CustomTrustStore`, and no
online revocation or AIA fetch (`DisableCertificateDownloads = true`,
`RevocationMode = NoCheck`). Do this in the product code the test drives where the product already
uses a custom trust store; otherwise change only the test setup. The judgement the tests pin must
not change.

## Acceptance criteria

- [ ] Notes name the cause of the "unknown chain building error", found by reading what the two tests build.
- [ ] Both tests pass in 20 runs in a row: `dotnet test Curl.Networking.UnitTests --filter "FullyQualifiedName~JudgeCertificateOfClientCertificateRequest"`, repeated with a PowerShell loop.
- [ ] `dotnet build` is clean, the fast tests of `Curl.Networking.UnitTests` are green, and `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary` shows 0 failing members when the product code changed.

## Notes

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: ceff46a3 895867ac 758abf2a.
