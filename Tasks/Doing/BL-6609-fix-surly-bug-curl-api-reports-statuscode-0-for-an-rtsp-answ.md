---
id: BL-6609
title: Fix Surly bug: Curl.Api reports StatusCode 0 for an RTSP answer with a body
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Api/Curl.Api/Messages, Hosts/Api/Curl.Api.UnitTests]
requirement: none
created: 2026-12-09
completed:
---
# BL-6609 — Fix Surly bug: Curl.Api reports StatusCode 0 for an RTSP answer with a body

## Goal

An RTSP request through `Curl.Api` whose answer is `RTSP/1.0 200 OK` with a body reports `StatusCode` 200, `ReasonPhrase` `OK`, the response's `Info`, and no status line among `Headers`.

## Context

Reported by the Surly book's `surly-bc` session on 2026-12-09, against `v0.4.0-preview.16`. It is not part of the 2026-12-09T1223 report: Surly has the finding in its own `Factory/Decisions-Inbox.md`, not yet filed there. An RTSP `DESCRIBE` whose answer carries an SDP body gives `CurlResponse.StatusCode` 0 and an all-zero `Info`, though surl answered `200 OK`. `ReasonPhrase` is empty, and `RTSP/1.0 200 OK` appears as an entry in `Headers`.

Likely cause: `ResponseHeaderCollector.Take` (`Hosts/Api/Curl.Api/Messages/ResponseHeaderCollector.cs`) starts a response only on a line beginning `HTTP/`. An RTSP status line is therefore parsed as a header field, and `StatusCode` and `ReasonPhrase` are never set. `CurlClient.SendAsync.cs` builds `StatusCode` from `StatusCodeOf(collector, info)`. Find out why `Info` is all zero as well: either the RTSP transfer leaves it unfilled, or the client drops it. If the cause is in the engine or the RTSP handler rather than `Curl.Api`, widen `touches` to the files concerned and record why in Notes. libcurl reports an RTSP answer's code through `CURLINFO_RESPONSE_CODE`, and curl's header callback is given the RTSP status line like any other.

## Acceptance criteria

- [ ] A `Curl.Api` unit test sends an RTSP `DESCRIBE` over a fake connection whose answer is `RTSP/1.0 200 OK` with a `Content-Type: application/sdp` body, and asserts `StatusCode` 200, `ReasonPhrase` "OK", the body, and that no entry in `Headers` is the status line.
- [ ] The same test asserts the response's `Info` carries the response code 200 (not all zero), or the Notes say which `Info` fields libcurl leaves zero for RTSP and the test asserts those.
- [ ] A test for an RTSP answer with no body gives the same status, reason phrase and headers.
- [ ] HTTP responses are unchanged: the existing `Curl.Api.UnitTests` fast tests pass.
- [ ] `dotnet build` is clean, and `Measure-CodeQuality.ps1 -Library Curl.Api` (plus any other library changed) reports 0 failing members.

## Notes

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: e732f598 be7d2234 feda30ee e4004e33 f4a0fb47.
