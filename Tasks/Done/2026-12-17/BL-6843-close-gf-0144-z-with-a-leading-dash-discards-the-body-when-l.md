---
id: BL-6843
title: Close GF-0144: -z with a leading dash discards the body when Last-Modified equals the given date
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Http.UnitLibrary, Curl.Original.Protocol.Http.UnitTests, Curl.Original.Protocol.File.UnitLibrary, Curl.Original.Protocol.File.UnitTests]
requirement: none
created: 2026-12-16
completed: 2026-12-17
---
# BL-6843 — Close GF-0144: -z with a leading dash discards the body when Last-Modified equals the given date

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0144 (-z with a leading dash discards the body when Last-Modified equals the given date), so a later gap analysis measures each of `behaviour:test3059` as `match`.

## Context

- Finding: GF-0144, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test3059`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

test3059 (-z "-Wed, 01 Jan 2020 00:00:00 GMT" against a Last-Modified of the same second): expected 'reference curl exits 0; stdout 10 bytes: hello\x0A200\x0A', actual '<verify><stdout> differs at byte 0 (line 1): expected "hello\n", got "304\n"'. A file:// URL whose file has exactly that time differs the same way when probed by hand: the reference prints the file, Curl prints nothing. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data" "$env:TEMP/raw.json" 3059

Suggestion, copied from the finding:

Make an equal date meet If-Unmodified-Since, as curl 8.24.0's Curl_meets_timecondition does (lib/transfer.c: the document is refused only when timeofdoc > timevalue). In Curl.Original.Protocol.Http.UnitLibrary, HttpDownloadConditions.IsMet uses 'time < condition.ValueUnixSeconds' for IfUnmodifiedSince; use '<='. In Curl.Original.Protocol.File.UnitLibrary, FileProtocolHandler.MeetsKnownTimeCondition uses 'fileSeconds < conditionSeconds'; use '<='. FtpTimeCondition already accepts equality, and If-Modified-Since stays strict.

## Acceptance criteria

- [x] `behaviour:test3059`: Curl answers what curl 8.24.0 answers, `reference curl exits 0; stdout 10 bytes: hello\x0A200\x0A`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Equal times now meet If-Unmodified-Since (curl 8.24.0 Curl_meets_timecondition refuses only when timeofdoc > timevalue): HttpDownloadConditions.IsMet and FileProtocolHandler.MeetsKnownTimeCondition use <=. Two older tests pinned the equal case as refused; they now pin it as delivered. test3059 added to the ratchet. No option changed, so --ai-help is unaffected.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: ffa68bce 1fd5de8c 28346828.
- 2026-12-17: Doing -> Done. Equal times now meet If-Unmodified-Since as curl 8.24.0 does; test3059 ratcheted
