---
id: BL-7123
title: Send an Age field with a response --cache-dir answers without validation
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary, Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitTests]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7123 — Send an Age field with a response --cache-dir answers without validation

## Goal

A response `--cache-dir` writes from the directory without contacting the origin carries an `Age` header field with its current age.

## Context

RFC 9111 section 4 says a cache MUST generate `Age` when it reuses a stored response without validating it. Read from `StoredResponseOutput` and `HttpCacheTransferHook` during BL-7078, which writes the stored fields only; not measured with a test.

## Acceptance criteria

- [x] A test pins the `Age` field, its value from an injected clock, on a reused stored response.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

A response reused without validation now carries one `Age` field with its current age in whole seconds (`StoredResponse.WithAge`), in place of any it arrived with; a 304-revalidated answer and the cache's own 504 get none. Spec conformance (RFC 9111 §4, §5.1), no ADR. `ReusedResponseAgeTests` failed (3 of 4) before the fix.
Verified on Windows: HttpCache.UnitTests 245 passed, 1 skipped; Conformance.Extended 1751 passed, 1 skipped; Composition 90 passed; no failing member.

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 4b322334 c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51256300823 passed on Windows, Linux and quality; macOS tests are skipped
