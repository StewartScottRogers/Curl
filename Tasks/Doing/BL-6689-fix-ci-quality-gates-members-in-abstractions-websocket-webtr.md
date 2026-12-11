---
id: BL-6689
title: Fix CI quality gates: members in Abstractions, WebSocket, WebTransport and the HTTP cache extension outside the coverage and complexity gates
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrlHostNameMapping.cs, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsProtocolHandler.cs, Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitLibrary/Session/WebTransportQuicDialer.cs, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/CacheDirectory.cs]
requirement: none
created: 2026-12-10
completed:
---
# BL-6689 — Fix CI quality gates: members in Abstractions, WebSocket, WebTransport and the HTTP cache extension outside the coverage and complexity gates

## Goal

Every member listed below is back inside the four quality gates (100% line and branch coverage, cyclomatic complexity <= 10, CRAP <= 30), so the CI "Quality gates" job passes again.

## Context

CI run 48665941158 (work/dark-factory, commit 84f22ff172, 2026-12-10) failed "Quality gates (windows-latest)": Measure-CodeQuality.ps1 reported these members outside a gate. They were changed by the fitness-review lanes of 2026-12-10 (tasks archived in Tasks/Done/2026-12-10), which ran unit tests but not the quality script. Complexity is measured from the coverage report (stricter than CA1502 for async methods and lambdas). Fix by splitting methods into well-named smaller ones and adding focused tests for uncovered lines and branches; never change behaviour, never touch CodeMetricsConfig.txt, never exclude code from coverage.

- CurlUrlHostNameMapping.AppendMapped (complexity)
- WsProtocolHandler.SendUploadAsync (line, branch)
- WebTransportQuicDialer.HandshakeOverOpenedAsync (line, branch)
- CacheDirectory.CreateTheDirectory (line)

## Acceptance criteria

- [ ] Each member above (or what it was split into) has 100% line and branch coverage and complexity <= 10, shown by running Measure-CodeQuality.ps1 for the affected libraries (or the coverage collector on their test projects) and quoted in Notes.
- [ ] Behaviour is unchanged: the affected libraries' .UnitTests projects pass with --filter "TestCategory!=Integration", including every FitnessStd/FitnessExt test.
- [ ] dotnet build -warnaserror is clean for the changed projects.

## Notes

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: d882e423 b78514e6 330152ad.
