---
id: BL-6680
title: ws:// -T: measure and match %{size_upload} when a send fails partway (STD-422 follow-up)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: []
requirement: none
created: 2026-12-10
completed:
---
# BL-6680 — ws:// -T: measure and match %{size_upload} when a send fails partway (STD-422 follow-up)

## Goal

When a `ws://` or `wss://` upload (`-T`) fails partway through a send, `%{size_upload}` reports what curl 8.23.0 reports for the same failure, not always 0.

## Context

Follow-up from BL-6621 (fitness finding STD-422, review 2026-12-10T1200). BL-6621 added `WsReadAheadConnection.cs` so the ws handler reads while it uploads; its lane noted that `%{size_upload}` still reads 0 when a send fails partway. Whether curl reports the bytes sent was not measured. Measure System32 curl.exe (Windows) and, if possible, the OpenSSL build with a WebSocket server that closes the connection mid-upload (extend `Record-CurlExchange.ps1` if it has no WebSocket mode; no Python). Then match it. BL-6669 and ADR-1610 show the `UploadSizeIsFinal` mechanism a handler uses to report its own upload size on failure.

## Acceptance criteria

- [ ] curl 8.23.0's `%{size_upload}` and exit code for a ws upload cut off mid-send are measured and written in Notes.
- [ ] Curl reports the same; a unit test in the WebSocket protocol's `.UnitTests` project pins it with a scripted connection that fails partway through the upload.
- [ ] Transfers without an upload and successful uploads are unchanged; the BL-6621 back-pressure test still passes.
- [ ] `dotnet build -warnaserror` is clean and the changed code keeps 100% line and branch coverage and complexity <= 10.

## Notes

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: f615da41 56516c52 831b368d ac2f57ed.
