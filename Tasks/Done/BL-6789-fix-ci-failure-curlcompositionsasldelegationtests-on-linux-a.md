---
id: BL-6789
title: Fix CI failure CurlCompositionSaslDelegationTests on Linux and macOS
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console.UnitTests/CurlCompositionSaslDelegationTests.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6789 — Fix CI failure CurlCompositionSaslDelegationTests on Linux and macOS

## Goal
CurlCompositionSaslDelegationTests passes on Linux and macOS as on Windows.


## Context
CI run 49875286112 (also 697fdb502d, 22bc722bda), ubuntu-latest and macos-latest, Fast tests. First failing commit bf34e9b4db (BL-6743, ADR-1643). RunAsync_ServerOffersOnlyGssapi_AsksTheKerberosContextForTheDelegationLevel: 'ASSERT exit code: expected 94, actual 67' and 'requested delegation: expected None, actual <empty>'. curl 8.24.0 sasl_choose_krb5 off Windows chooses GSSAPI for a user with a non-empty password only when GSSAPI is the preferred mechanism, so the test (user EXAMPLE\u:p, no preference) is wrong off Windows; the product is right.


## Acceptance criteria
- [x] The test passes --login-options AUTH=GSSAPI so GSSAPI is preferred on every platform, and the dotnet build is clean
- [x] Curl.Console.UnitTests fast tests pass


## Notes

Root cause: curl 8.24.0 off Windows picks GSSAPI for a user with a password only when preferred (ADR-1643); the test never preferred it. Product unchanged.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 1c784870 7275f93d.
- 2026-12-16: Doing -> Done. SASL delegation test prefers GSSAPI with AUTH=GSSAPI so it holds off Windows
