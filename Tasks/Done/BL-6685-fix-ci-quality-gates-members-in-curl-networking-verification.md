---
id: BL-6685
title: Fix CI quality gates: members in Curl.Networking verification, SslStream, QUIC and CONNECT, and Curl.Tls outside the coverage and complexity gates
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ConnectTunnelVerboseLines.cs, Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs, Security/Tls/Curl.Tls.UnitLibrary/Tls13ClientHandshake.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6685 — Fix CI quality gates: members in Curl.Networking verification, SslStream, QUIC and CONNECT, and Curl.Tls outside the coverage and complexity gates

## Goal

Every member listed below is back inside the four quality gates (100% line and branch coverage, cyclomatic complexity <= 10, CRAP <= 30), so the CI "Quality gates" job passes again.

## Context

CI run 48665941158 (work/dark-factory, commit 84f22ff172, 2026-12-10) failed "Quality gates (windows-latest)": Measure-CodeQuality.ps1 reported these members outside a gate. They were changed by the fitness-review lanes of 2026-12-10 (tasks archived in Tasks/Done/2026-12-10), which ran unit tests but not the quality script. Complexity is measured from the coverage report (stricter than CA1502 for async methods and lambdas). Fix by splitting methods into well-named smaller ones and adding focused tests for uncovered lines and branches; never change behaviour, never touch CodeMetricsConfig.txt, never exclude code from coverage.

- ConnectTunnelVerboseLines.ReportReplyHead (complexity)
- QuicDialer.Failed (complexity)
- QuicDialer.PrepareTls (complexity)
- ServerCertificateVerification.Judge (complexity)
- SslStreamTlsProvider.ReportTlsSetupFailure (complexity)
- Tls13ClientHandshake.ReceiveCertificateRequest (complexity)

## Acceptance criteria

- [x] Each member above (or what it was split into) has 100% line and branch coverage and complexity <= 10, shown by running Measure-CodeQuality.ps1 for the affected libraries (or the coverage collector on their test projects) and quoted in Notes.
- [x] Behaviour is unchanged: the affected libraries' .UnitTests projects pass with --filter "TestCategory!=Integration", including every FitnessStd/FitnessExt test.
- [x] dotnet build -warnaserror is clean for the changed projects.

## Notes

Measured from the Cobertura reports of Curl.Networking.UnitTests (5772 passed) and Curl.Tls.UnitTests (1384 passed), not Measure-CodeQuality.ps1 (whole-solution msbuild load, coordinator note). Each member was split into smaller methods with unchanged behaviour; the existing tests already cover every part. After the split, line/branch/complexity: ReportReplyHead 1/1/8, UnfoldFirstLine 1/1/2 (EndOfLineAt 2, StartsContinuation 6), QuicDialer.Failed 1/1/8, PrepareTls 1/1/8 (HelloProfileFor 2, CurvesRefusal 2, ReportedExitAndMessage 4), ServerCertificateVerification.Judge 1/1/6 (WithPinnedPublicKey 6), SslStreamTlsProvider.ReportTlsSetupFailure 1/1/4 (IsTlsSetupFailure 10), Tls13ClientHandshake.ReceiveCertificateRequest 1/1/6 (AcceptCertificateRequestFields 8). dotnet build is clean for both libraries.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: d882e423 b78514e6 330152ad.
- 2026-12-10: Doing -> Done. Split the six members; all inside the four gates, measured from Cobertura
