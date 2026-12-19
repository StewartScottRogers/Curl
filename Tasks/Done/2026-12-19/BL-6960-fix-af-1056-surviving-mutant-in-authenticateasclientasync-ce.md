---
id: BL-6960
title: Fix AF-1056: Surviving mutant in AuthenticateAsClientAsync (CertificateCheckingTlsProvider.cs:18): handshook: true -> handshook: false
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Certificates/CertificateCheckingTlsProvider.cs]
requirement: none
created: 2026-12-19
completed: 2026-12-19
---
# BL-6960 — Fix AF-1056: Surviving mutant in AuthenticateAsClientAsync (CertificateCheckingTlsProvider.cs:18): handshook: true -> handshook: false

## Goal

The defect the audit office reported as AF-1056 is fixed: its reproduction no longer reproduces, so a re-audit can close the finding.

## Context

Filed from audit finding AF-1056 (Medium, quality auditor), which Stewart accepted. The finding's file is on the audit office's paths, which a dark factory lane may not read or run; everything this task needs is below.

Location: `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Certificates/CertificateCheckingTlsProvider.cs:18`

Location: `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Certificates/CertificateCheckingTlsProvider.cs:18`

Mutant handshook: true -> handshook: false survived every test in the twin .UnitTests project (seed 875604 sample). The events overload of AuthenticateAsClientAsync tells the certificate check hooks whether a handshake happened. The test of that overload (TlsProviderOver_WithEvents_ChecksTheUpgradeAndKeepsAnAcceptedOne) only checks the result and that events were passed, so the hooks' handshake decision is unchecked on this path.

Reproduction: the audit office's mutation test changed `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Certificates/CertificateCheckingTlsProvider.cs line 18` as the evidence above describes (the mutant operator is `true`), and every test still passed. Check it by hand, not with the audit tools: make that one change, run the library's `.UnitTests` project, see a test fail, and revert the change. The audit office reruns its mutation test on the re-audit.

The finding closes only when a later re-audit by the quality auditor confirms the fix, never because this task reaches Done.

## Acceptance criteria

- [x] With the mutant the evidence describes applied by hand at `Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Certificates/CertificateCheckingTlsProvider.cs line 18`, at least one fast test fails, and with it reverted they all pass; Notes name the test that kills it.
- [x] `dotnet build` and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) pass.

## Notes

Killed by new test TlsProviderOver_WithEventsAndAnUpgradeReportingNoCertificate_StillChecksItAsAHandshake (CertificateCheckHooksTests): the events overload returning a connection with no peer certificates must still reach a refusing hook (exit 60). Verified by hand: with line 18 changed to handshook: false that test alone fails (189 pass, 1 fail); reverted, all 190 pass. Test-only change; no production code changed, so no Measure-CodeQuality run.

## Log

- 2026-12-19: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: f2636688 9742157d.
- 2026-12-19: Doing -> Done. Mutant killed by a new focused test; verified by hand
