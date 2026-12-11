---
id: BL-6684
title: Fix CI quality gates: members in hand-built TLS in Curl.Networking outside the coverage and complexity gates
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltHandshakeMessageTrace.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsConnection.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6684 — Fix CI quality gates: members in hand-built TLS in Curl.Networking outside the coverage and complexity gates

## Goal

Every member listed below is back inside the four quality gates (100% line and branch coverage, cyclomatic complexity <= 10, CRAP <= 30), so the CI "Quality gates" job passes again.

## Context

CI run 48665941158 (work/dark-factory, commit 84f22ff172, 2026-12-10) failed "Quality gates (windows-latest)": Measure-CodeQuality.ps1 reported these members outside a gate. They were changed by the fitness-review lanes of 2026-12-10 (tasks archived in Tasks/Done/2026-12-10), which ran unit tests but not the quality script. Complexity is measured from the coverage report (stricter than CA1502 for async methods and lambdas). Fix by splitting methods into well-named smaller ones and adding focused tests for uncovered lines and branches; never change behaviour, never touch CodeMetricsConfig.txt, never exclude code from coverage.

- HandBuiltHandshakeMessageTrace.ReportAlpnOffer (branch)
- HandBuiltHandshakeMessageTrace.ReportHeld (complexity)
- HandBuiltTlsConnection.ReadAsync (line, branch, complexity)
- HandBuiltTlsProvider.AuthenticateWithAsync (complexity)
- HandBuiltTlsProvider.ConnectionOver (complexity)
- HandBuiltTlsProvider.ReportFailedHandshake (complexity)

## Acceptance criteria

- [x] Each member above (or what it was split into) has 100% line and branch coverage and complexity <= 10, shown by running Measure-CodeQuality.ps1 for the affected libraries (or the coverage collector on their test projects) and quoted in Notes.
- [x] Behaviour is unchanged: the affected libraries' .UnitTests projects pass with --filter "TestCategory!=Integration", including every FitnessStd/FitnessExt test.
- [x] dotnet build -warnaserror is clean for the changed projects.

## Notes

Measured with the coverage collector on Curl.Networking.UnitTests alone (`dotnet test -m:2 --filter "TestCategory!=Integration" --collect "Code Coverage;Format=cobertura"`), not Measure-CodeQuality.ps1: its whole-solution build crashed msbuild nodes on memory with six lanes running, as the coordinator advised. Every member of the three classes is at 100% line and branch; complexities (Cobertura):

- HandBuiltHandshakeMessageTrace.ReportAlpnOffer 4 (new test for the no-list case), ReportHeld 8 (split out ReportHeldMessage 4, IsServerChangeCipherSpec 4).
- HandBuiltTlsConnection.ReadAsync 2 (was 0.95 line, 0.75 branch): the OpenSSL build's rethrow of the server's alert has its own catch clause, so the collector credits it, and a new test (HandBuiltTlsConnectionServerAlertTests) covers it; split out AlertReadFailureAsync 4, ThrowWhenEndedWithoutCloseNotify 6.
- HandBuiltTlsProvider.AuthenticateWithAsync 8 (split out NewMessageTrace 2, ObserverOf 2, FailPreparationAsync 2, Connected 1); ConnectionOver 2 (SchannelConnectionOver 4, OpenSslConnectionOver 1); ReportFailedHandshake 6 (LoadedCaCertificates 4, AlpnOfferReported 2).

Curl.Networking.UnitTests: 5774 passed, 34 skipped, 0 failed.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: d882e423 b78514e6 330152ad.
- 2026-12-10: Doing -> Done. Listed hand-built TLS members split and covered: 100% line and branch, complexity at most 8
