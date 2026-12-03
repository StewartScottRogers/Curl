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
completed:
---
# BL-6297 — Fix CI failure Find_LocationHeader_IsTheRedirectTargetResolvedAgainstTheRequestUrl on Linux and macOS

## Goal

An RTSP reply's path-absolute `Location` (`/other`) resolves against the request URL on Windows, Linux and macOS alike.

## Context

CI runs 47104133200 and 47105785614 fail on Linux and macOS (not Windows) in `Curl.Original.Protocol.Rtsp.UnitTests/RtspRedirectAndSessionOriginTests.cs`, `Find_LocationHeader_IsTheRedirectTargetResolvedAgainstTheRequestUrl ("/other","rtsp://127.0.0.1:47950/other")`: expected `rtsp://127.0.0.1:47950/other`, actual `/other`. First failing commit 5c830a14e4 (BL-6279). `RtspRedirectLocation.Find` asked `Uri.TryCreate(location, UriKind.Absolute, ...)` whether the value is absolute; off Windows `/other` parses as the absolute URI `file:///other`, so it was returned as sent.

## Acceptance criteria

- [ ] The failing test passes on Windows, Linux and macOS; the cause is named in Notes.
- [ ] A focused unit test pins path-absolute and network-path Locations resolving against the request URL, one that would fail on Unix before the fix (reasoned from Uri behaviour, since Linux cannot be run here).
- [ ] Build is clean with warnings as errors, the Rtsp fast tests are green, and `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Rtsp.UnitLibrary` shows 0 failing members.

## Notes

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 36562513 79c37147 71ac0e30.
