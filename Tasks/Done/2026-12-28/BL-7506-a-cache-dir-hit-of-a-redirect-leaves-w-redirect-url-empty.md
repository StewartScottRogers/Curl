---
id: BL-7506
title: A --cache-dir hit of a redirect leaves -w %{redirect_url} empty
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/HttpCache/Curl.Extension.HttpCache.UnitLibrary/HttpCacheTransferHook.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7506 — A --cache-dir hit of a redirect leaves -w %{redirect_url} empty

## Goal

A --cache-dir hit of a 3xx with a Location reports -w %{redirect_url} as the download did.

## Context

Found while working BL-7464 (2026-12-27): `HttpCacheTransferHook.Answered` builds the report without `RedirectUrl`. Without -L only; under -L the redirect is not served from the cache (ADR-2002). Read from the code, not measured.

## Acceptance criteria

- [x] A hit of a stored 301 with a relative `Location` reports the same absolute redirect URL as the download.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- The cache entry now keeps the download's redirect URL (magic line CURL-HTTP-CACHE 2; older entries read as misses). The extension cannot call curl's own resolver, and a second resolver would differ from it.
- Touched StoredResponse.cs, StoredResponseEncoding.cs and ADR-1020 besides the hook.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 273a88d1 1d8582bd c271975f 5b435bc9.
- 2026-12-28: Doing -> Done. CI run 52256631712 passed
