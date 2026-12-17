---
id: BL-6816
title: The HTTP/2 stream window is grown with one WINDOW_UPDATE, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/Cgr277Tests.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/Cgr281Tests.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.Http2.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/HttpProtocolHandlerTests.H2cUpgrade.cs, Documentation/Product/Http2OriginRecordings.md]
requirement: none
created: 2026-12-16
completed:
---
# BL-6816 — The HTTP/2 stream window is grown with one WINDOW_UPDATE, as curl 8.24.0

## Goal

Curl sends one WINDOW_UPDATE that grows a new HTTP/2 stream's receive window, where it sends two, as curl 8.24.0 does.

## Context

Found by BL-6811 (ADR-1641 step 3), row [416] of `Documentation/Planning/Curl-8.24.0-Fixes.md`. Upstream commit 9914cce89a67 `http2: avoid doubling the receive window increase` (lib/http2.c `cf_h2_update_local_win`): `nghttp2_session_set_local_window_size()` already queues the WINDOW_UPDATE when the window grows, so 8.23.0 and earlier sent the same increment a second time via `nghttp2_submit_window_update()`; 8.24.0 removes the second one and calls `nghttp2_session_consume(.., 0)` instead, which sends nothing when no consumed bytes are pending. `Http2Session.StreamWindowUpdateCount = 2` and `SendStreamWindowUpdatesAsync` mirror the old doubling (`> WINDOW_UPDATE stream 1 increment 10420225   (twice)` in `Documentation/Product/Http2OriginRecordings.md`, measured with curl 8.18.0 and 8.22.0). Not measurable here: the only curl with HTTP/2 on this machine is 8.18.0 (WinGet), and the Windows Schannel builds of 8.22.0 and 8.23.0 have no HTTP/2; the difference is read from the upstream diff and the recorded old behaviour. The increment values (10420225 on the first stream before the peer acknowledges SETTINGS, 10420224 after) do not change.

## Acceptance criteria

- [ ] `Http2Session` sends one WINDOW_UPDATE per new stream (also after an h2c upgrade), with the unchanged increment, and a focused unit test in `Curl.Original.Protocol.Http.UnitTests` pins the one frame on the wire.
- [ ] The tests that pinned two frames (`Cgr277Tests`, `Cgr281Tests`, `HttpProtocolHandlerTests.Http2`, `HttpProtocolHandlerTests.H2cUpgrade`) and the `(twice)` lines of `Documentation/Product/Http2OriginRecordings.md` say one, with the note that curl 8.24.0 changed it (BL-6811 [416]).
- [ ] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green for the Http UnitTests and `Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Http.UnitLibrary` reports no member outside the four gates.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 7b2554fe 60908a74 8b1785e3.
