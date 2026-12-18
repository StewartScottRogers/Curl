---
id: BL-6779
title: SASL does not pick GSSAPI by itself when a password is given
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary/SaslMechanismRanking.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapAuthentication.cs, Security/Authentication/Curl.Authentication.UnitTests, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6779 - SASL does not pick GSSAPI by itself when a password is given

## Goal

With a password, IMAP (and POP3 and SMTP) choose PLAIN or LOGIN over GSSAPI unless GSSAPI is asked for, so test5033, test5036 and test5037 pass.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `sasl: avoid automatic GSSAPI selection with password [367]`. BL-6743 filed the cases 5033 to 5037 for it; 5034 and 5035 already pass.

Measured: test5033 (server offers `AUTH GSSAPI PLAIN`): upstream sends `A002 AUTHENTICATE PLAIN`, Curl `A002 AUTHENTICATE GSSAPI`. test5037 (domain-qualified user and password): upstream `AUTHENTICATE PLAIN`, Curl `GSSAPI`. test5036 (server offers only GSSAPI, plus `LOGINDISABLED`): upstream sends only `A001 CAPABILITY` and fails; Curl sends `A002 AUTHENTICATE GSSAPI`. test5034 (`--login-options AUTH=GSSAPI`, a password) and test5035 (empty password) keep selecting GSSAPI.

## Acceptance criteria

- [x] test5033, test5036 and test5037 pass, and test5034 and test5035 still pass.
- [x] The same ranking is used for POP3 and SMTP, shown by a unit test each.
- [x] Cases 5033, 5036 and 5037 are added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

BL-6743 had already made the ranking and IMAP's preference right; what kept 5033, 5036 and 5037 failing on Windows was EngineComposition.CreateSaslAuthenticator, which left SaslAuthenticator.WordsGssapiFailuresAsSspi at its platform default (true on Windows) under the conformance runner's hand-built contexts. It now sets it from MatchesSspiBuild(securityContexts). POP3 and SMTP read only the first or last AUTH= value (not curl's accumulated preference), so AUTH=GSSAPI;AUTH=PLAIN there is not the same as in IMAP: left as is, out of this task's touches.
## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 87b75db6 45076149 6cebaf5c 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. SASL GSSAPI-with-password ranking now holds under the conformance runner; cases 5033, 5036, 5037 listed
