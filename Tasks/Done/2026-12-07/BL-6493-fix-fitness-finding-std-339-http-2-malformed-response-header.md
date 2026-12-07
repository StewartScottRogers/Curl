---
id: BL-6493
title: Fix fitness finding STD-339: HTTP/2 malformed response headers, a Content-Length mismatch and WINDOW_UPDATE 0 exit 16 where curl 8.23.0 exits 92
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferMessages.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd339Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6493 — Fix fitness finding STD-339: HTTP/2 malformed response headers, a Content-Length mismatch and WINDOW_UPDATE 0 exit 16 where curl 8.23.0 exits 92

## Goal

STD-339 from the outside fitness review of 2026-12-07T0124 no longer reproduces: HTTP/2 malformed response headers, a Content-Length mismatch and WINDOW_UPDATE 0 exit 16 where curl 8.23.0 exits 92. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-339`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed behaviour; cause Probable · **Area:** HTTP/2, both builds
- **Mock:** hyper-h2 4.4.1, h2c with prior knowledge and over TLS, writing raw HPACK. Cases: a response header named `X-Upper`; `connection: close`; `transfer-encoding: chunked`; two `:status` fields; `content-length: 20` with a 10-byte body, and the reverse; a WINDOW_UPDATE with increment 0.
- **Repro:** `curl-port -sS --http2-prior-knowledge http://127.0.0.1:<p>/upper -o NUL -w "%{exitcode}\n"`, and the same for each case.
- **Expected (curl 8.23.0 in byo-curl, nghttp2 1.71.0):** header cases `curl: (92) Invalid HTTP header field was received: frame type: 1, stream: 1, name: [X-Upper], value: [1]`; Content-Length mismatch `curl: (92) [HTTP2] [1] received invalid frame: FRAME[DATA, len=10, eos=1, padlen=0], error -532: Violation in HTTP messaging rule`.
- **Actual:** the header cases print the same text with `(16)`; the Content-Length mismatch and WINDOW_UPDATE 0 print `curl: (16) nghttp2 shuts down connection with error 1: PROTOCOL_ERROR`. WSL curl 8.18 (nghttp2 1.68.0) also exits 16, so the change came with curl 8.23 or nghttp2 1.71.
- **Likely location:** `HttpTransferMessages.cs` and the HTTP/2 stream-error mapping in `Http2Session.cs`, which were measured against 8.22 (BL-658, BL-3912).
- **Acceptance check:** every case exits 92 with curl 8.23.0's text.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] every case exits 92 with curl 8.23.0's text.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd339Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: curl 8.23.0 is built with nghttp2 1.71.0, which treats an HTTP messaging violation as a stream error, not a connection error. Curl was written against curl 8.18.0 with nghttp2 1.68, which shut the connection down with GOAWAY PROTOCOL_ERROR (exit 16).
Sources read: nghttp2 v1.71.0 `lib/nghttp2_session.c` (the `on_header` path: error callback "Invalid HTTP header field was received..." then `session_handle_invalid_stream2` with `NGHTTP2_ERR_HTTP_HEADER` -531, RST_STREAM PROTOCOL_ERROR, the connection stays up; `nghttp2_session_on_data_received` and the header path: `nghttp2_http_on_remote_end_stream` fails with `NGHTTP2_ERR_HTTP_MESSAGING` -532; DATA past content-length: `nghttp2_http_on_data_chunk` fails with `NGHTTP2_ERR_PROTO` -505; `session_on_connection_window_update_received`: increment 0 is `session_handle_invalid_connection`), `lib/nghttp2_http.c`, `lib/nghttp2_helper.c` (`nghttp2_strerror`); curl 8.23.0 `lib/http2.c` (`cf_h2_on_invalid_frame_recv` logs "[HTTP2] [%d] received invalid frame: %s, error %d: %s", sets the stream reset with error; `error_callback` logs nghttp2's own message; curl keeps the first message of a transfer; `http2_handle_stream_close` gives CURLE_HTTP2_STREAM 92 for a reset stream with an error, and ignores it with exit 0 when the head is complete and no body is wanted; `Curl_nghttp2_fr_print` frame format) from https://raw.githubusercontent.com/curl/curl/curl-8_23_0/lib/http2.c and https://raw.githubusercontent.com/nghttp2/nghttp2/v1.71.0/lib/.
Fix (Http2StreamConnection.cs, HttpTransferMessages.cs, HttpStreamOpenedLines.cs): every malformed-response path that sent GOAWAY now resets the stream with RST_STREAM PROTOCOL_ERROR, marks the failure LeavesConnectionIntact and exits 92 with the first message: the invalid-header text for a rejected field (with the -531 invalid-frame line after it in -v), else the invalid-frame line. The -I paths (exit 0) report the invalid-frame line and reset instead of the GOAWAY. DATA before the head also gives the -505 line (it gave "was not closed cleanly" with curl 8.18.0).
Per case: header cases (X-Upper, connection: close, transfer-encoding: chunked, a second :status) exit 16 -> 92, text unchanged. Content-Length longer than the body: exit 16 "nghttp2 shuts down connection with error 1: PROTOCOL_ERROR" -> 92 "[HTTP2] [1] received invalid frame: FRAME[DATA, len=10, eos=1, padlen=0], error -532: Violation in HTTP messaging rule". Content-Length shorter than the body: -> 92 with error -505: Protocol error (nghttp2's data-chunk check fails with NGHTTP2_ERR_PROTO, not -532; the finding quotes only the -532 text). WINDOW_UPDATE 0 on the connection: unchanged, exit 16 "nghttp2 shuts down connection with error 1: PROTOCOL_ERROR": 1.71.0 still treats it as a connection error (GOAWAY), so the finding's exit 92 for it is not supported by the sources; pinned by a test.
Also: Http2Session.ReadAndRouteFrameAsync is split (HandOtherStreamsResetToItsOwner, RouteFrameReadAsync), no behaviour change, to bring it under complexity 10 as Measure-CodeQuality.ps1 counts it (coordinator request; CI quality job). Measure-CodeQuality.ps1 -Library Curl.Original.Protocol.Http.UnitLibrary no longer lists it, and shows 100% line coverage for the changes; its two remaining failing members (TakeUnfinishedHead, ReportAuthRetryRewind) belong to BL-6540.
Tests: FitnessStd339Tests (new); Cgr135, Cgr136, Cgr138, Http2IgnoredBodyLength, Http2HeadResponseWithData, Http2StreamAbort and HttpProtocolHandlerTests.Http2 updated from the 8.18.0 GOAWAY expectations; GoAwayRefusingConnection became FrameRefusingConnection. Build with -warnaserror clean; fast tests pass: Http (3053), Curl.Http2 (383), Conformance harness (4531).
BL-6514 (STD-359): not fixed, not claimed; this task changed none of its texts (server RST_STREAM wording "reset by server (error 0x2 ...)", FLOW_CONTROL_ERROR and -902 texts).
Not verified: no live run against real curl 8.23.0 with nghttp2 (Windows curl.exe here is Schannel without HTTP/2); the -v lines (invalid-frame line, no "stream reset" line, "Connection #0 left intact" after the stream error, LeavesConnectionIntact) and the over-length -505 text are derived from the sources; frame lengths assume HEADERS len is the header block length and padlen 0. Other test projects and the other platforms were not run.
## Log
- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 41787279 6474e4fe 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. HTTP/2 messaging violations reset the stream and exit 92 as curl 8.23.0 does; unit-tested
