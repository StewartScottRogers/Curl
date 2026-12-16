---
id: BL-6761
title: Cookie parsing follows curl 8.24.0: last Expires wins, invalid Max-Age and slashless path are ignored, no path means /
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Cookies/Curl.Cookies.UnitLibrary/SetCookieParser.cs, Transfer/Cookies/Curl.Cookies.UnitLibrary/CookieStore.cs, Transfer/Cookies/Curl.Cookies.UnitTests, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed:
---
# BL-6761 - Cookie parsing follows curl 8.24.0: last Expires wins, invalid Max-Age and slashless path are ignored, no path means /

## Goal

Curl reads Set-Cookie headers as curl 8.24.0 does, so upstream cases test31 and test3612 pass.

## Context

This is ADR-1641 step 3 (curl 8.24.0), filed by BL-6748. Upstream fixes in the 8.24.0 `RELEASE-NOTES`:

- `cookie: use the last Expires attribute [435]`
- `cookie: an invalid max-age value should just be ignored [432]`
- `cookie: ignore path if not starting with slash [433]`
- `cookie: consider no path set to be "/" [195]`

Measured at the BL-6747 re-vendor: test31 (changed) fails at jar line 11, test3612 (new) fails with a duplicated cookie. test31 now also sends `Set-Cookie: badpath=yes; path=slashless`, `invalid=max; max-age=bb;`, `lastexp=yes; expires=Thu, 01 Jan 1970 00:00:10 GMT; expires=Fri Feb 13 11:56:27 GMT 2037; expires=bad`, `maxagewins=yes; max-age=99999999; expires=Thu, 01 Jan 1970 00:00:10 GMT`, `=content;` and a name ending in a TAB.

## Acceptance criteria

- [ ] test31 passes: the jar written holds `test31.curl FALSE /we/want FALSE %days[400] maxagewins yes`, `... %days[400] lastexp yes`, `... FALSE 0 invalid max` and `... FALSE 0 badpath yes` (a path not starting with `/` is ignored, so the cookie takes the default path).
- [ ] test3612 passes: `Cookie: withpath=name; nopath=import` is sent once, a cookie without a path counting as path `/`, so the imported `nopath` replaces the updated one.
- [ ] Cases 31 and 3612 are added to `Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour without the upstream case (ADR-0482).
- [ ] `powershell -NoProfile -File Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 5dc80ed1 2b09e822 bd8dc606 095c3e65 b1ad44ec.
