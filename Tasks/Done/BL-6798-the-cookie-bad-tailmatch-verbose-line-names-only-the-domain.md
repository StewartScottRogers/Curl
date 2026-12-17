---
id: BL-6798
title: The cookie bad-tailmatch verbose line names only the domain, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Cookies/Curl.Cookies.UnitLibrary/SetCookieParser.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6798 — The cookie bad-tailmatch verbose line names only the domain, as curl 8.24.0

## Goal

With `-v -b ""` or `-c jar`, a Set-Cookie whose domain does not match the host logs `* skipped cookie with bad tailmatch domain: <domain>` and a single line end, as curl 8.24.0.

## Context

Filed by BL-6785 (ADR-1641 step 3). Upstream `cookie: show only the domain in the bad tailmatch message [431]` (case 1737). Measured 2026-12-16 against `Set-Cookie: a=1; domain=.example.com; Path=/` from localhost: curl 8.24.0 prints `* skipped cookie with bad tailmatch domain: example.com` then the header line; Curl prints `... domain: example.com; Path=/` (the rest of the header) and the text carries its own CRLF besides the line end, so a blank line follows. A value with trailing spaces (`Domain=example.com  `) prints `example.com` in curl. `SetCookieParser.cs` line 443 builds the text from `headerValue[(part.ValueStart + dotLength)..]` plus `\r\n`.

## Acceptance criteria

- [x] The message holds only the domain (leading dot removed, as curl) and no CR or LF of its own.
- [x] `SetCookieParserTests` and `CookieStoreTests.ParserRefusals` expectations are updated to match.
- [x] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

The parser now refuses with the trimmed domain (leading dot removed) and no CR or LF; the unused header-value parameter and ValueStart were removed. Case 1737 cannot go on the ratchet: it uses a Perl postcheck the harness skips (the ratchet test fails with 'now skipped'), so its unit tests pin the line instead. Gates measured from Curl.Cookies.UnitTests only.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 74922d6f 2ac84136 5f6ca825.
- 2026-12-16: Doing -> Done. The bad-tailmatch cookie verbose line names only the domain with a single line end, as curl 8.24.0
