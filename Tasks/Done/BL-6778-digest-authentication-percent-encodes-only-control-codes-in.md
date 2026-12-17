---
id: BL-6778
title: Digest authentication percent-encodes only control codes, in quoted values
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary/DigestAuthenticator.cs, Security/Authentication/Curl.Authentication.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6778 - Digest authentication percent-encodes only control codes, in quoted values

## Goal

The Digest header keeps non-ASCII bytes of the user name and realm as they are and encodes only control codes, so test3221 passes.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fix: `digest: only percent-encode control codes in quoted values [112]`.

Measured: test3221 (changed) uses `http://hello%0a%0d%c3%a9:there@HOST:PORT/ --digest` and the realm `testrealm%0a%0d` followed by byte pair `C3 81`; upstream sends `Authorization: Digest username="hello%0A%0D\xC3\xA9", realm="testrealm%0a%0d\xC3\x81", nonce="1053604145", uri="/", response="cdc6cf8d0f1ff0d4fa29399d6b57889f"`. Curl differs at protocol byte 159.

## Acceptance criteria

- [x] test3221 passes (the response hash is computed from the raw bytes).
- [x] Case 3221 is added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

DigestQuoting.Quote now percent-encodes only bytes below 0x20 and 0x7f (curl 8.24.0); bytes 0x80 and above go raw. Tests that pinned %C3%A9 and %E9 now expect raw bytes. Case 3221 added to the ratchet; DigestQuotingTests pin it.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: e2634991 1a18f9a4 095c3e65 b1ad44ec.
- 2026-12-16: Doing -> Done. Digest quoting percent-encodes only control codes; test3221 passes
