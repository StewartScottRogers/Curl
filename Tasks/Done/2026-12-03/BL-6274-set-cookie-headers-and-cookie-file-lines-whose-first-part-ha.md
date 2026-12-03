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
completed: 2026-12-03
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

- [x] Notes record the exact `-v` line curl 8.23.0 prints for each of the three inputs, measured with the 8.23.0 reference.
- [x] `SetCookieParserNamelessFirstPartTests` pins that Curl prints the same line and drops the cookie, and the old silence expectations are updated.
- [x] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green for `Curl.Cookies.UnitTests`, and `Measure-CodeQuality.ps1 -Library Curl.Cookies.UnitLibrary` shows 0 failing members.

## Notes

Measured 2026-12-03 with the reference curl 8.23.0 (Git for Windows ucrt64, Schannel) through `Record-CurlExchange.ps1`, `curl -s -v`:

- Header `Set-Cookie: ;a=b`: `* invalid cookie, dropped`.
- Header `Set-Cookie: ;=x;a=b`: `* invalid cookie, dropped`.
- `-b` file line `Set-Cookie: =v;`: `* invalid cookie, dropped`. Also `;a=b`, `;=x;a=b`, `=`, `=v; X=<01>`, `;;`, an empty `Set-Cookie:` and blanks only, `=v` with no or two blanks or a tab, `; ;a=b`, `; =v`: every one prints that same line, and none sends a Cookie header. A bare file line `=v;` (no `Set-Cookie:` prefix) is a Netscape line and prints nothing.
- The header inputs already printed the line in Curl (`Parse_NamelessFirstPart_ReportsInvalidCookie` pinned it). The silence was only in cookie-file lines, where Curl skipped a nameless first part (so `;a=b` stored cookie `a`) or dropped it without a line. Fix: `SetCookieParser.SkipsNamelessPart` no longer exempts a cookie-file line, so the first part is refused as `invalid cookie, dropped` in both. A later nameless part in a file line still ends the reading as before.
- Tests: new `SetCookieParserNamelessFirstPartTests`; the old silence expectations in `CookieStoreTests.CookieFileRefusals.cs` now expect the line, and the obsolete `ParseFromCookieFile_NamelessFirstPart_ReadsTheNextPartAsTheCookie` and the header test it moved were replaced. Cookies 586 passed, Engine 3402, Console 3594, Conformance 4472 (fast tests, 0 failed); whole-solution build 0 warnings, 0 errors.
- Quality: `Measure-CodeQuality.ps1 -Library Curl.Cookies.UnitLibrary` (full run was slow and its dependent-project test runs died on an SDK-resolver error, so the Cookies tests were run with the script's coverage collector and scored with `-SkipTestRun -ResultsDirectory`): line 100, branch 100, 0 failing members, max complexity 10.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: cb430327 73850c73 f2c8f7bb.
- 2026-12-03: Doing -> Done. Nameless first part in a header or -b file line prints invalid cookie, dropped as curl 8.23.0 does; tests and quality green.
