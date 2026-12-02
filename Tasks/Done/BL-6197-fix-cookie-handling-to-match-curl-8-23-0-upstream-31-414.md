---
id: BL-6197
title: Fix cookie handling to match curl 8.23.0 (upstream 31, 414)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6191]
touches: [Curl.Cookies.UnitLibrary, Curl.Cookies.UnitTests, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6197 — Fix cookie handling to match curl 8.23.0 (upstream 31, 414)

## Goal

Curl's cookie engine behaves as curl 8.23.0's, and upstream cases 31 and 414 pass again.

## Context

BL-6191 re-vendored the upstream test data at `curl-8_23_0` and took upstream cases 31, 414 off `PassingUpstreamCases.txt` because their expectations changed in 8.23.0. test31's cookie jar differs at line 11 (`test31.curl` entry); test414 expects no `Cookie: second=originaltoken` header on its second request. Measure real curl 8.23.0 with `Record-CurlExchange.ps1` before pinning output; the touches are a best guess from the symptom, widen them as the lane rules allow.

## Acceptance criteria

- [x] Upstream cases 31, 414 pass and are back on `PassingUpstreamCases.txt`.
- [x] Each fix has a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- [x] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Real curl here is 8.22, so 8.23.0 was inferred from the upstream cases: a blank before the `=` makes `secure` and `httponly` flags and the value is ignored (`secure = 1`, `httponly =rubbish`); `HTTPONLY=1` and `Secure=` stay plain attributes as pinned earlier. Fix in `SetCookieParser` (`BlankBeforeEquals`), DataRows in `SetCookieParserTests`, cases 31 and 414 back on the ratchet. Cookies quality gate: 0 failing members.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 904fa9cc 02de8c5f 44447f62.
- 2026-12-02: Doing -> Done. Cookie parser reads a blank-before-= secure/httponly as the flag as curl 8.23.0 does; upstream 31 and 414 pass and are back on the ratchet
