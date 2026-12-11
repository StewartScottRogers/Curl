---
id: BL-6687
title: Fix CI quality gates: members in POP3, SMTP, RTSP and TELNET outside the coverage and complexity gates
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3Session.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3SessionMessages.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpProtocolHandler.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspReplyReader.cs, Original/Protocols/Telnet/Curl.Original.Protocol.Telnet.UnitLibrary/TelnetProtocolHandler.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6687 — Fix CI quality gates: members in POP3, SMTP, RTSP and TELNET outside the coverage and complexity gates

## Goal

Every member listed below is back inside the four quality gates (100% line and branch coverage, cyclomatic complexity <= 10, CRAP <= 30), so the CI "Quality gates" job passes again.

## Context

CI run 48665941158 (work/dark-factory, commit 84f22ff172, 2026-12-10) failed "Quality gates (windows-latest)": Measure-CodeQuality.ps1 reported these members outside a gate. They were changed by the fitness-review lanes of 2026-12-10 (tasks archived in Tasks/Done/2026-12-10), which ran unit tests but not the quality script. Complexity is measured from the coverage report (stricter than CA1502 for async methods and lambdas). Fix by splitting methods into well-named smaller ones and adding focused tests for uncovered lines and branches; never change behaviour, never touch CodeMetricsConfig.txt, never exclude code from coverage.

- Pop3Session.RunAsync (complexity)
- Pop3SessionMessages.IsWrittenByVerbose (complexity)
- SmtpProtocolHandler.WithColonReplyLines (branch)
- RtspReplyReader.ReadHeadAsync (complexity)
- TelnetProtocolHandler.StampTimings (branch)

## Acceptance criteria

- [x] Each member above (or what it was split into) has 100% line and branch coverage and complexity <= 10, shown by running Measure-CodeQuality.ps1 for the affected libraries (or the coverage collector on their test projects) and quoted in Notes.
- [x] Behaviour is unchanged: the affected libraries' .UnitTests projects pass with --filter "TestCategory!=Integration", including every FitnessStd/FitnessExt test.
- [x] dotnet build -warnaserror is clean for the changed projects.

## Notes

Measured with the coverage collector on the four .UnitTests projects (the Measure-CodeQuality.ps1 run builds the whole solution and was too slow on the loaded host). Pop3Session.RunAsync cx 10 (split into OpenAndTransferAsync, FailNulByteInLineAsync, FailSaslAuthentication); IsWrittenByVerbose cx 1; RtspReplyReader.ReadHeadAsync cx 8; SmtpProtocolHandler.WithColonReplyLines and TelnetProtocolHandler.StampTimings now internal and tested directly (line 100%, branch 100%, cx 4). All four .UnitTests projects pass.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: d882e423 b78514e6 330152ad.
- 2026-12-10: Doing -> Done. members split and tested, inside the quality gates
