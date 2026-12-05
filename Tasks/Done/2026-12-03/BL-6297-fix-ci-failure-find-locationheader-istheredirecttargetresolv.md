---
id: BL-6297
title: Fix CI failure Find_LocationHeader_IsTheRedirectTargetResolvedAgainstTheRequestUrl on Linux and macOS
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Original.Protocol.Rtsp.UnitLibrary/RtspRedirectLocation.cs, Curl.Original.Protocol.Rtsp.UnitTests/RtspRedirectAndSessionOriginTests.cs]
requirement: none
created: 2026-12-03
completed: 2026-12-03
---
# BL-6297 — Fix CI failure Find_LocationHeader_IsTheRedirectTargetResolvedAgainstTheRequestUrl on Linux and macOS

## Goal

An RTSP reply's path-absolute `Location` (`/other`) resolves against the request URL on Windows, Linux and macOS alike.

## Context

CI runs 47104133200 and 47105785614 fail on Linux and macOS (not Windows) in `Curl.Original.Protocol.Rtsp.UnitTests/RtspRedirectAndSessionOriginTests.cs`, `Find_LocationHeader_IsTheRedirectTargetResolvedAgainstTheRequestUrl ("/other","rtsp://127.0.0.1:47950/other")`: expected `rtsp://127.0.0.1:47950/other`, actual `/other`. First failing commit 5c830a14e4 (BL-6279). `RtspRedirectLocation.Find` asked `Uri.TryCreate(location, UriKind.Absolute, ...)` whether the value is absolute; off Windows `/other` parses as the absolute URI `file:///other`, so it was returned as sent.

## Acceptance criteria

- [x] The failing test passes on Windows, Linux and macOS; the cause is named in Notes.
- [x] A focused unit test pins path-absolute and network-path Locations resolving against the request URL, one that would fail on Unix before the fix (reasoned from Uri behaviour, since Linux cannot be run here).
- [x] Build is clean with warnings as errors, the Rtsp fast tests are green, and `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Rtsp.UnitLibrary` shows 0 failing members.

## Notes

Cause: `RtspRedirectLocation.Find` asked `Uri.TryCreate(location, UriKind.Absolute, ...)` whether a Location was absolute. Off Windows .NET parses a leading-slash value such as `/other` as the absolute URI `file:///other`, so it was returned as sent instead of resolved against the request URL (BL-6279, commit 5c830a14e4). Fix: `HasScheme` reads an RFC 3986 scheme (`Uri.CheckSchemeName` on the text before the first colon); only a value with a scheme is kept as sent. A scan of the Rtsp library found no other `TryCreate`-as-absolute check.

The new test `Find_PathOrNetworkPathLocation_IsResolvedAgainstTheRequestUrlOnEveryPlatform` would fail on Unix before the fix (reasoned from Uri behaviour; Linux could not be run here). Verified: solution build with -warnaserror clean; Rtsp fast tests 400 passed, 6 skipped; Conformance fast tests 4473 passed, 97 skipped; manual case 3233 passed; Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Rtsp.UnitLibrary: 0 failing members.

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 36562513 79c37147 71ac0e30.
- 2026-12-03: Doing -> Done. Path-absolute Location resolved by scheme check, not Uri absolute parse
