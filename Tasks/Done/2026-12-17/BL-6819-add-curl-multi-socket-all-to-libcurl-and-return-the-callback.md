---
id: BL-6819
title: Add curl_multi_socket_all to Libcurl and return the callback error from it, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Libcurl/Libcurl/Multi/Sockets/CurlMulti.Sockets.cs, Hosts/Libcurl/Libcurl.UnitTests/Multi/Sockets/CurlMultiSocketAllTests.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6819 — Add curl_multi_socket_all to Libcurl and return the callback error from it, as curl 8.24.0

## Goal

Libcurl offers curl_multi_socket_all, which returns the error of the multi handle's perform instead of overwriting it, as curl 8.24.0.

## Context

Found by BL-6788 (curl 8.24.0 fixes). `multi: return the error from curl_multi_socket_all [131]` (4c0e5e07c9) keeps a perform error (such as the timer callback failing with `CURLM_ABORTED_BY_CALLBACK`) instead of letting the later event reassessment overwrite it; upstream's unit3230 expects `CURLM_ABORTED_BY_CALLBACK` from `curl_multi_socket_all` after the timer callback returned -1. `Libcurl` has no `curl_multi_socket_all` (and no deprecated `curl_multi_socket`) at all: `CurlMulti.Sockets.cs` holds only `SocketActionAsync` and `Assign`, and nothing in the repository names `curl_multi_socket_all`. Both functions are still in libcurl 8.24.0 (deprecated since 7.19.6).

## Acceptance criteria

- [x] A test in `Libcurl.UnitTests` (`CurlMultiSocketAllTests.cs`) shows the new `CurlMulti` member for `curl_multi_socket_all` (named as the Glossary names such calls) runs the handles like `curl_multi_socket_action` with `CURL_SOCKET_TIMEOUT` and answers `CurlMultiCode.AbortedByCallback` when the timer callback returns -1, and `Ok` otherwise, with the running count.
- [x] A test shows it answers `BadHandle` after cleanup and `RecursiveApiCall` from inside a transfer callback, as `SocketActionAsync` does.
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on the changed libraries reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Decided in ADR-1649: the deprecated `curl_multi_socket` is added beside it as `CurlMulti.SocketAsync`, and `curl_multi_socket_all` as `CurlMulti.SocketAllAsync`; both are `SocketActionAsync` with no events, so the engine's existing callback-error answer is the result. After cleanup `CurlMulti` throws `ObjectDisposedException` like `SocketActionAsync` (`BadHandle` is what the engine answers once its own handle is disposed; both are tested). Upstream case 3230 was already in the ratchet. Quality measured from Libcurl.UnitTests only: 0 failing members.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: ba5a53df 92f355d6 b65a25f1.
- 2026-12-16: Doing -> Done. Libcurl has CurlMulti.SocketAllAsync and SocketAsync (curl_multi_socket_all and curl_multi_socket) over the socket action, ADR-1649
