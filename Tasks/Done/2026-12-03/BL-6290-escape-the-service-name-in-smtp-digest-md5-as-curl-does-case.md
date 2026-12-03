---
id: BL-6290
title: Escape the service name in SMTP DIGEST-MD5 as curl does (case 2967)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Authentication.UnitLibrary/SaslDigestMd5.cs, Curl.Authentication.UnitTests/SaslDigestMd5Tests.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed: 2026-12-03
---
# BL-6290 — Escape the service name in SMTP DIGEST-MD5 as curl does (case 2967)

## Goal

Upstream cases test2967 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: the DIGEST-MD5 response differs when the user name and service name contain quotes.
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test2967: test2967 fails: <verify><protocol> differs at byte 233 (line 3): expected "dXNlcm5hbWU9InVzXCJlciIscmVhbG09ImN1XCJybCIsbm9uY2U9IjUzMDBkMTdhMWQ2OTViZDQxMWU0Y2RmOTZmOTU0OGMyM2NlZDYxNzUiLGNub25jZT0iMzQzMzMyMzEzNTMzMzIzMTM2MzMzMjMxMzc...
- curl 8.23.0 source to compare: lib/vauth/digest.c (Curl_auth_create_digest_md5_message).
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [x] upstream test2967 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

Curl's own DIGEST-MD5 answer now escapes the nonce and the digest-uri (service name) with Quoted(), as curl 8.23.0 auth_digest_string_quoted does; the response hash still uses them as given. test2967 passes through the manual runner (1 passed) and is on PassingUpstreamCases.txt; ratchet 2072 passed, 0 failed. Curl.Authentication.UnitTests 1075 passed, 6 skipped. Full dotnet build clean (0 warnings, 0 errors). Measure-CodeQuality.ps1 -Library Curl.Authentication.UnitLibrary: 0 failing members.

## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: bc88135e 3e765149.
- 2026-12-03: Doing -> Done. Fixed: case 2967 passes, quality gates hold
