---
id: BL-7526
title: Off Windows, Negotiate without libgssapi_krb5 exits 2 on a NetSecurityNative type initializer instead of using the hand-built route
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7526 — Off Windows, Negotiate without libgssapi_krb5 exits 2 on a NetSecurityNative type initializer instead of using the hand-built route

## Goal

<!-- One sentence: the observable outcome once this task is done. -->

## Context

<!-- Why this matters, and where to start: requirement IDs, ADRs, projects, files, upstream curl links with the curl version. -->

## Acceptance criteria

- [x] Where `libgssapi_krb5` cannot be loaded, Negotiate and Kerberos take the hand-built route and make no `NegotiateAuthentication`, pinned in `SystemGssApiLibraryTests.cs`.

## Notes
- 2026-12-28, session lane 2: fixed, ADR-2020. Without `libgssapi_krb5` in the dotnet alpine image, `--negotiate` and `--proxy-negotiate` now end with the connect error (exit 7), no runtime lines. curl links the library, so nothing to measure.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: fbecace0.
- 2026-12-28: Doing -> Done. CI run 52281117745 passed
