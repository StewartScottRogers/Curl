---
id: BL-7653
title: Fix AF-1111: No test pins that a good OCSP staple does not clear a chain error that carries no status
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs]
requirement: none
created: 2026-12-30
completed: 2026-12-30
---
# BL-7653 — Fix AF-1111: No test pins that a good OCSP staple does not clear a chain error that carries no status

## Goal

The defect the audit office reported as AF-1111 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1111 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs:752`

Location: `Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs:752`

`chainStatus.Length > 0` survives as `>= 0`. With an empty status list the `All(...)` that follows is true, so a good staple would remove RemoteCertificateChainErrors although nothing says the fault was a revocation status. That guard is what makes this certificate decision refuse when the reason is unknown, and no test covers it. Medium, because I did not establish that a real handshake reports a chain error with no status.

Reproduction: the audit office's mutation test changed `Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs line 752` as the evidence above describes (the mutant operator is `>`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs line 752`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by `Judge_GoodStapleForAChainErrorThatCarriesNoStatus_IsStillRefused`, mutant applied by hand. It judges against the system store: with `--cacert` the chain's statuses decide and the error flags do not show. Tests only. Networking.UnitTests: 8569 passed, 39 skipped.

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 9a37bcee 9742157d.
- 2026-12-30: Doing -> Done. Build and fast tests passed in CI run 52873976784.
