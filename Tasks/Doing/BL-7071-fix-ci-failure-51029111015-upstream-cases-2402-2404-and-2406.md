---
id: BL-7071
title: Fix CI failure 51029111015: upstream cases 2402, 2404 and 2406 hang on Windows
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Http2/Curl.Http2.UnitLibrary/Http2Connection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpConnectionSend.cs]
requirement: none
created: 2026-12-22
completed:
---
# BL-7071 — Fix CI failure 51029111015: upstream cases 2402, 2404 and 2406 hang on Windows

## Goal

Upstream cases 2402, 2404 and 2406 (HTTP/2 over HTTPS) pass on every run on Windows.

## Context

CI run 51029111015, commit 0f13ed4c0b (BL-6979), Windows: all three cases "did not finish within 30 seconds" on every attempt; Linux and macOS passed, and so did Windows at ef07eaf2d6. The commits between change HTTP/2 code only in BL-6979, which also changed `HttpConnectionSend`; BL-6978 changed GOAWAY handling shortly before, so an intermittent hang from either is possible. Find the cause; do not raise the time limit or take a case off the list.

## Acceptance criteria

- [ ] The cause of the hang is named in Notes, with how it was reproduced or why it cannot be.
- [ ] A deterministic unit test pins it.
- [ ] The three cases pass 20 times in a row on Windows.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 36721a84 d8d42033 b867d7fa c271975f efc6e1b7.
