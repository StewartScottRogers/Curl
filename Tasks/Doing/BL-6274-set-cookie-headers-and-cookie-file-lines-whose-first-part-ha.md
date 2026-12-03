---
id: BL-6274
title: Set-Cookie headers and cookie-file lines whose first part has no name print -v "invalid cookie, dropped", as curl 8.23.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cookies.UnitLibrary/SetCookieParser.cs, Curl.Cookies.UnitTests/SetCookieParserNamelessFirstPartTests.cs]
requirement: none
created: 2026-12-03
completed:
---
# BL-6274 — Set-Cookie headers and cookie-file lines whose first part has no name print -v "invalid cookie, dropped", as curl 8.23.0 does

## Goal

A `Set-Cookie` header, or a cookie-file line, whose first part has no name gives the same `-v` output as
curl 8.23.0. The cookie is still dropped.

## Context

This is a follow-up to BL-6262 (GF-0109, commit `18b3f015af`). That lane measured the 8.23.0
reference (`%LOCALAPPDATA%\Curl\reference\PortableGit-2.56.1.2\ucrt64\bin\curl.exe`, not the 8.22.0
curl on PATH) with `Record-CurlExchange.ps1`, using these inputs:

- `Set-Cookie: ;a=b`
- `Set-Cookie: ;=x;a=b`
- a `-b` file line `=v;`

curl prints `* invalid cookie, dropped`, or close to it, for each. Curl prints nothing, and the
existing tests in `SetCookieParserTests` pin that silence. curl 8.23.0's `lib/cookie.c`
(`parse_cookie_header`) has the exact text and shows when it is printed. Re-measure each input
before pinning anything.

## Acceptance criteria

- [ ] Notes record the exact `-v` line curl 8.23.0 prints for each of the three inputs, measured with the 8.23.0 reference.
- [ ] `SetCookieParserNamelessFirstPartTests` pins that Curl prints the same line and drops the cookie, and the old silence expectations are updated.
- [ ] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green for `Curl.Cookies.UnitTests`, and `Measure-CodeQuality.ps1 -Library Curl.Cookies.UnitLibrary` shows 0 failing members.

## Notes

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: cb430327 73850c73 f2c8f7bb.
