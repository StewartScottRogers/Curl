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
completed: 2026-12-03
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

- [x] Notes name the cause of the "unknown chain building error", found by reading what the two tests build.
- [x] Both tests pass in 20 runs in a row: `dotnet test Curl.Networking.UnitTests --filter "FullyQualifiedName~JudgeCertificateOfClientCertificateRequest"`, repeated with a PowerShell loop.
- [x] `dotnet build` is clean, the fast tests of `Curl.Networking.UnitTests` are green, and `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary` shows 0 failing members when the product code changed.

## Notes

Cause: both tests (and the handshake test beside them) mint a new RSA key on every run but always under the same
subject names, `CN=STD250 Root` and `CN=STD250 Intermediate`. The Windows chain engine caches certificates by
name (inferred: only the names were varied in the scratch test, the cache itself was not inspected), so a copy left from an earlier run (a different key, same subject) conflicts with the new one and
`X509Chain.Build` throws `CryptographicException` HResult 0x80131501, "An unknown chain building error occurred",
instead of returning false. A scratch test with fresh names built the same chain (partial or complete) every time;
the same scratch test with the STD250 names threw every time on this machine. The policy was never the problem:
the tests already use `CustomRootTrust` with the test's own root and `NoCheck`, and the product's chain policy
already does the same, so no product code changed. A leftover from another run or machine is what made it
intermittent elsewhere.

Fix: `CreateAuthority` in `ClientCertificateRequiredAlertTests.cs` appends a fresh GUID to the subject it is given, so
no run reuses a name. What the tests assert is unchanged.

Measured: before the fix the two tests failed 6 of 6 runs here (also alone). After: 20 of 20 consecutive runs of
`FullyQualifiedName~JudgeCertificateOfClientCertificateRequest` passed (4 tests each). Whole-solution `dotnet build`:
0 warnings, 0 errors. `Curl.Networking.UnitTests` fast tests: 5222 passed, 33 skipped, 0 failed.
`Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary` ran its test run to the end and reported
0 failing member(s), covering BL-6266's Networking change too. The product code did not change in this task.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: ceff46a3 895867ac 758abf2a.
- 2026-12-03: Doing -> Done. Chain tests minted new keys under fixed subject names; unique subjects per run fixed it, 20/20 passes, quality 0 failing
