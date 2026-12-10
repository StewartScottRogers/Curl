---
id: BL-6609
title: Fix Surly bug: Curl.Api reports StatusCode 0 for an RTSP answer with a body
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Api/Curl.Api/Messages, Hosts/Api/Curl.Api.UnitTests, Transfer/Engine/Curl.Engine.UnitLibrary/TransferHeaderStore.cs, Transfer/Engine/Curl.Engine.UnitTests]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6609 — Fix Surly bug: Curl.Api reports StatusCode 0 for an RTSP answer with a body

## Goal

An RTSP request through `Curl.Api` whose answer is `RTSP/1.0 200 OK` with a body reports `StatusCode` 200, `ReasonPhrase` `OK`, the response's `Info`, and no status line among `Headers`.

## Context

Reported by the Surly book's `surly-bc` session on 2026-12-09, against `v0.4.0-preview.16`. It is not part of the 2026-12-09T1223 report: Surly has the finding in its own `Factory/Decisions-Inbox.md`, not yet filed there. An RTSP `DESCRIBE` whose answer carries an SDP body gives `CurlResponse.StatusCode` 0 and an all-zero `Info`, though surl answered `200 OK`. `ReasonPhrase` is empty, and `RTSP/1.0 200 OK` appears as an entry in `Headers`.

Likely cause: `ResponseHeaderCollector.Take` (`Hosts/Api/Curl.Api/Messages/ResponseHeaderCollector.cs`) starts a response only on a line beginning `HTTP/`. An RTSP status line is therefore parsed as a header field, and `StatusCode` and `ReasonPhrase` are never set. `CurlClient.SendAsync.cs` builds `StatusCode` from `StatusCodeOf(collector, info)`. Find out why `Info` is all zero as well: either the RTSP transfer leaves it unfilled, or the client drops it. If the cause is in the engine or the RTSP handler rather than `Curl.Api`, widen `touches` to the files concerned and record why in Notes. libcurl reports an RTSP answer's code through `CURLINFO_RESPONSE_CODE`, and curl's header callback is given the RTSP status line like any other.

## Acceptance criteria

- [x] A `Curl.Api` unit test sends an RTSP `DESCRIBE` over a fake connection whose answer is `RTSP/1.0 200 OK` with a `Content-Type: application/sdp` body, and asserts `StatusCode` 200, `ReasonPhrase` "OK", the body, and that no entry in `Headers` is the status line.
- [x] The same test asserts the response's `Info` carries the response code 200 (not all zero), or the Notes say which `Info` fields libcurl leaves zero for RTSP and the test asserts those.
- [x] A test for an RTSP answer with no body gives the same status, reason phrase and headers.
- [x] HTTP responses are unchanged: the existing `Curl.Api.UnitTests` fast tests pass.
- [x] `dotnet build` is clean, and `Measure-CodeQuality.ps1 -Library Curl.Api` (plus any other library changed) reports 0 failing members.

## Notes

- Cause: two parsers only recognised `HTTP/` status lines. `ResponseHeaderCollector.Take` (Curl.Api) kept `RTSP/1.0 200 OK` as a header, so StatusCode and ReasonPhrase stayed unset; `TransferHeaderStore.RecordLine` (engine) did the same, so the live `Info.ResponseCode` (set by `ShowResponseHeadOnInfo` when the body starts, before the transfer ends and the report replaces Info) stayed 0 when `SendAsync` returned.
- Quality: Curl.Api and Curl.Engine.UnitLibrary measure 0 failing members (RecordLine hit complexity 12 with the inline check; extracted IsStatusLine).
- Info: the test asserts Info.ResponseCode 200 (live, set by ShowResponseHeadOnInfo as the head is read).
- Fix: both accept a line starting `RTSP/` as a status line. `HttpVersion` stays 0 for RTSP (no CURL_HTTP_VERSION value), as libcurl.
- touches widened to the engine files because the engine cause is in `TransferHeaderStore`; end-to-end tests live in Curl.Engine.UnitTests because Curl.Api.UnitTests has no RTSP stand-in (it uses `RtspPacedConnector` there, reached through `CurlClient`, as `ScpUploadThroughCurlApiTests` does). Curl.Api.UnitTests gets a collector unit test.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: e732f598 be7d2234 feda30ee e4004e33 f4a0fb47.
- 2026-12-09: Doing -> Done. RTSP status line parsed as a status line in ResponseHeaderCollector and TransferHeaderStore; tests added
