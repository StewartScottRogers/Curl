---
id: BL-6817
title: CURL_PUSH_ERROROUT ends the parent transfer with CURLE_RECV_ERROR, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/ManagedMultiTransfer.Info.cs, Transfer/Engine/Curl.Engine.UnitLibrary/EngineHttp2PushSink.cs, Transfer/Engine/Curl.Engine.UnitTests/ManagedMultiTransferTests.Limits.cs, Transfer/Engine/Curl.Engine.UnitTests/EngineHttp2PushSinkTests.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6817 — CURL_PUSH_ERROROUT ends the parent transfer with CURLE_RECV_ERROR, as curl 8.24.0

## Goal

A multi handle whose push callback answers CURL_PUSH_ERROROUT ends the parent transfer with CURLE_RECV_ERROR (56), as curl 8.24.0 does, where Curl ends it with CURLE_HTTP2 (16).

## Context

Found by BL-6811 (ADR-1641 step 3), row [64] of `Documentation/Planning/Curl-8.24.0-Fixes.md`. Upstream commit a51ead94687e `http2: fail the parent transfer on CURL_PUSH_ERROROUT` (lib/http2.c `on_stream_frame`): in 8.22.0 and 8.23.0 the answer was overwritten by the result of `nghttp2_submit_rst_stream()`, so the parent completed with success; 8.24.0 rejects the pushed stream (RST_STREAM CANCEL) and sets the parent stream's `xfer_result` to `CURLE_RECV_ERROR` when none is set, then marks the parent dirty. The documented behaviour (CURLMOPT_PUSHFUNCTION: "returns an error back on the parent stream making it get closed with an error") is now the real one. Curl: `ManagedMultiTransfer.OfferPush` sets `parentEntry.ForcedResult = CurlCode.Http2` and `EngineHttp2PushSink` / `ManagedMultiTransferTests.Limits` / `EngineHttp2PushSinkTests` pin `CurlCode.Http2`. Not measurable live here: the Windows reference curl builds have no HTTP/2 and no libcurl push callback harness exists; the difference is read from the upstream diff.

## Acceptance criteria

- [x] `OfferPush` ends the parent with `CurlCode.RecvError` on `CurlPushResult.ErrorOut` (an earlier failure of the parent stays), with the pushed stream still refused, and the doc comments of `ManagedMultiTransfer.OfferPush` and `EngineHttp2PushSink` say so.
- [x] `EngineHttp2PushSinkTests.TryAcceptPush_CallbackAnswersErrorOut_...` and `ManagedMultiTransferTests.Limits` `OfferPush_CallbackAnswersErrorOut_...` expect `CurlCode.RecvError` (renamed to say it).
- [x] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green for the Engine UnitTests and `Measure-CodeQuality.ps1 -Library Curl.Engine.UnitLibrary` reports no member outside the four gates.

## Notes

OfferPush now sets ForcedResult = RecvError (56) on ErrorOut; the pushed stream is still refused. ForcedResult has no other writer, so no earlier-failure case exists in the engine to preserve. Measured from Curl.Engine.UnitTests only: Measure-CodeQuality -Library Curl.Engine.UnitLibrary reports 0 failing members; Curl.Conformance.UnitTests green. No Libcurl push-callback test pinned exit 16 (only the constant is tested). Not ratchet-eligible: no upstream case exercises it.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 429289bc a36234d4 7dc11072.
- 2026-12-16: Doing -> Done. CURL_PUSH_ERROROUT ends the parent with CURLE_RECV_ERROR as curl 8.24.0
