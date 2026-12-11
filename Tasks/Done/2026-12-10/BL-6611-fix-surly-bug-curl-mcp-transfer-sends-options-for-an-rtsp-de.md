---
id: BL-6611
title: Fix Surly bug: curl-mcp transfer sends OPTIONS for an rtsp:// DESCRIBE or SETUP
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Mcp/Curl.Mcp.UnitLibrary, Hosts/Mcp/Curl.Mcp.UnitTests, Hosts/Mcp/Curl.Mcp/Tools/TransferMcpTool.cs, Hosts/Mcp/Curl.Mcp.IntegrationTests/Golden, Hosts/Mcp/Curl.Mcp.Protocol.UnitTests/Tools, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6611 — Fix Surly bug: curl-mcp transfer sends OPTIONS for an rtsp:// DESCRIBE or SETUP

## Goal

curl-mcp's `transfer` tool, given an `rtsp://` URL and an RTSP method such as `DESCRIBE` or `SETUP`, sends that method. Given a method it cannot send for RTSP, it returns a tool error instead of sending `OPTIONS` and reporting success.

## Context

Surly bug report `Z:\repos\Surly\Documentation\Bug-Reports\2026-12-10T0235-Curl-bug-report.md`, item 1 (Medium), found on v0.4.0-preview.16 against surl v0.1.18. `transfer` with `url` `rtsp://127.0.0.1:18556/hello.txt` and `method` `DESCRIBE` sends `OPTIONS * RTSP/1.0`, carrying over the call's `Accept` header. It returns `isError` false, `statusCode` 200 and `effectiveMethod` `OPTIONS`. `SETUP` with a `Transport` header does the same. The tool's schema (`Hosts/Mcp/Curl.Mcp/Tools/TransferMcpTool.cs`) says `method` is "The request method, sent as given". The report has a raw JSON-RPC repro.

`curl -X DESCRIBE rtsp://...` also sends `OPTIONS *`. That is upstream curl's own behaviour (ADR-0169) and stays unchanged: this task changes curl-mcp only. libcurl picks the RTSP request with `CURLOPT_RTSP_REQUEST`, not the custom method string, and Curl's engine already supports it. Decision, made by Claude under Stewart's delegation: for an `rtsp://` URL, `transfer` maps a `method` naming an RTSP request (OPTIONS, DESCRIBE, ANNOUNCE, SETUP, PLAY, PAUSE, TEARDOWN, GET_PARAMETER, SET_PARAMETER, RECORD) to `CURLOPT_RTSP_REQUEST`. It returns a tool error for any other method, and for a request that needs state a single call cannot give it, such as a missing session ID for PLAY. Record this in an ADR, refining the mapping where the engine's RTSP support requires it.

## Acceptance criteria

- [x] An ADR marked "Decided by Claude under Stewart's delegation" records how `transfer` treats `method` for `rtsp://` URLs, and how that differs from `curl -X`.
- [x] A Curl.Mcp unit test over a fake connection calls `transfer` on an `rtsp://` URL with `method` `DESCRIBE` and an `Accept: application/sdp` header. It asserts that the request line sent is `DESCRIBE rtsp://.../hello.txt RTSP/1.0` and that the result's `effectiveMethod` is `DESCRIBE`.
- [x] A test does the same for `SETUP` with a `Transport` header, and asserts `SETUP` and the `Transport` header are sent.
- [x] A test with a method that is not an RTSP request (for example `FOO`) on an `rtsp://` URL gets a tool error (`isError` true), with nothing sent.
- [x] The `transfer` tool's `method` description says how an `rtsp://` URL treats it. The golden `tools/list` files are updated to match, and the integration tests that read them still pass.
- [x] `curl -X DESCRIBE rtsp://...` is unchanged: its existing tests pass.
- [x] `dotnet build` is clean, the fast tests of every changed test project pass, and `Measure-CodeQuality.ps1` reports 0 failing members for every library changed.

## Notes

- 2026-12-10: Widened `touches` by the golden tools-list files, the Protocol.UnitTests golden responses and the ADR folder (all hold the changed `method` description or record the decision). ADR-1592. The tests assert the options the engine receives (CURLOPT_RTSP_REQUEST, stream URI, no custom request) and the result JSON over the fake easy handle, because `Curl.Mcp.UnitTests` cannot reach the internal engine or its fake connectors; the wire bytes for DESCRIBE with a stream URI are pinned by the engine's `RtspResponseThroughCurlApiTests`. `GET` (the schema default) on an rtsp:// URL stays `OPTIONS *`; PLAY, PAUSE, TEARDOWN and RECORD are tool errors (no session ID in one call).

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 3847bd31 873c7a25 851725d6 f6dabe39 ca71d18e 69c6501a 6fe2cb48.
- 2026-12-10: Doing -> Done. Fixed: transfer maps an rtsp:// method to CURLOPT_RTSP_REQUEST (ADR-1592); build clean, Mcp tests and quality gates pass.
