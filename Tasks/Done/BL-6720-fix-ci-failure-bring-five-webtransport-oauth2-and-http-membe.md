---
id: BL-6720
title: Fix CI failure: bring five WebTransport, OAuth2 and Http members back inside the quality gates
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitTests/WebTransportProtocolHandlerTests.cs, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2TransferHook.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.AttemptFailures.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests]
requirement: none
created: 2026-12-11
completed: 2026-12-11
---
# BL-6720 — Fix CI failure: bring five WebTransport, OAuth2 and Http members back inside the quality gates

## Goal

Bring WebTransportProtocolHandler.ExecuteAsync, OAuth2TransferHook.ExecuteAsync and AuthorizeAsync, HttpProtocolHandler.StreamRefusedOutcome and Http2StreamConnection.GoAwayFailure back inside the quality gates.

## Context

CI run 48735244344 (commit 49f0cf74c6), job Quality gates (windows-latest), reported these five: WebTransport ExecuteAsync branch 50% (BL-6715), OAuth2 ExecuteAsync and AuthorizeAsync complexity 12 (BL-6699, BL-6700, BL-6715), StreamRefusedOutcome branch 83.33%, GoAwayFailure branch 75% (BL-6693, BL-6694). Behaviour stays unchanged.

## Acceptance criteria

- [x] WebTransport ExecuteAsync has 100% branch coverage (tests for Http3, Qpack and HttpDatagram exceptions).
- [x] OAuth2TransferHook.ExecuteAsync and AuthorizeAsync complexity is at most 10, split into smaller named methods, tests green.
- [x] StreamRefusedOutcome has 100% line and branch coverage.
- [x] GoAwayFailure has 100% line and branch coverage.
- [x] Build with warnings as errors and the fast tests of the changed projects pass.

## Notes

Measured: WebTransport library 100% line, 100% branch, worst CRAP 10 (Measure-CodeQuality -Library; added Http3, Qpack, HttpDatagram and non-reset SocketException tests). OAuth2 library 100/100, 0 failing (ExecuteAsync and AuthorizeAsync split via AuthorizeWithDpopKeyIfAnyAsync and AuthorizationRefusalFor). Http cobertura: StreamRefusedOutcome line 1, branch 1, cx 6 (test: interim head then GOAWAY NO_ERROR); GoAwayFailure line 1, branch 1, cx 4 (test: error GOAWAY while a second stream has no head). Http, WebTransport, OAuth2 and Conformance.Extended fast tests green.

## Log

- 2026-12-11: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 8e710605 238b6c85 4ccb5bba 5a2578cc 2a849d84.
- 2026-12-11: Doing -> Done. Five members back inside the gates: WebTransport and OAuth2 libraries measured at 0 failing, Http members at 100% line and branch.
