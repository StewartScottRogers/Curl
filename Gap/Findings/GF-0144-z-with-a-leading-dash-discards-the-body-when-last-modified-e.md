---
id: GF-0144
title: -z with a leading dash discards the body when Last-Modified equals the given date
area: behaviour
platform: windows
key: behaviour:if-unmodified-since-equal-date-not-met
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-16_1923
closed: 2026-12-17_1320
regression: false
items: [behaviour:test3059]
touches: [Curl.Original.Protocol.Http.UnitLibrary, Curl.Original.Protocol.Http.UnitTests, Curl.Original.Protocol.File.UnitLibrary, Curl.Original.Protocol.File.UnitTests]
task: BL-6843
tasks: [BL-6843]
---
# GF-0144 - -z with a leading dash discards the body when Last-Modified equals the given date

## Summary

Curl differs from upstream curl in behaviour: -z with a leading dash discards the body when Last-Modified equals the given date.

## Evidence

test3059 (-z "-Wed, 01 Jan 2020 00:00:00 GMT" against a Last-Modified of the same second): expected 'reference curl exits 0; stdout 10 bytes: hello\x0A200\x0A', actual '<verify><stdout> differs at byte 0 (line 1): expected "hello\n", got "304\n"'. A file:// URL whose file has exactly that time differs the same way when probed by hand: the reference prints the file, Curl prints nothing. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.24.0/tests/data" "$env:TEMP/raw.json" 3059

## Suggestion

Make an equal date meet If-Unmodified-Since, as curl 8.24.0's Curl_meets_timecondition does (lib/transfer.c: the document is refused only when timeofdoc > timevalue). In Curl.Original.Protocol.Http.UnitLibrary, HttpDownloadConditions.IsMet uses 'time < condition.ValueUnixSeconds' for IfUnmodifiedSince; use '<='. In Curl.Original.Protocol.File.UnitLibrary, FileProtocolHandler.MeetsKnownTimeCondition uses 'fileSeconds < conditionSeconds'; use '<='. FtpTimeCondition already accepts equality, and If-Modified-Since stays strict.

## Measurements

- 2026-12-16_1923: 1 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-16_1923: Opened by gap-behaviour.
- 2026-12-16_2109: Filed BL-6843.
- 2026-12-17_1320: Closed: run 2026-12-17_1320 measured every item as match or excluded on windows.
