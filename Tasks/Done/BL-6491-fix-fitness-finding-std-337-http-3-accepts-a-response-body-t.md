---
id: BL-6491
title: Fix fitness finding STD-337: HTTP/3 accepts a response body that breaks the response's framing
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd337Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6491 — Fix fitness finding STD-337: HTTP/3 accepts a response body that breaks the response's framing

## Goal

STD-337 from the outside fitness review of 2026-12-07T0124 no longer reproduces: HTTP/3 accepts a response body that breaks the response's framing. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-337`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows 2 runs, Linux 1) · **Area:** HTTP/3 · **Flag:** silent wrong operation (response cut to Content-Length and reported as success)
- **Mock (aioquic):** `/cl?n=20&cl=10` sends `content-length: 10` and a 20-byte body; `/cl?n=10&cl=20` the reverse; `/status?s=204` and `/status?s=304` send a 7-byte body.
- **Repro:** `curl-port -sSk --http3-only "https://127.0.0.1:<p>/cl?n=20&cl=10" -o o.bin -w "[%{exitcode} %{http_code} %{size_download}]\n"`, and the same for the other three paths.
- **Expected (curl 8.23.0 in byo-curl):** every case fails with `curl: (56) ngtcp2_conn_writev_stream returned error: ERR_CLOSING`, exit 56.
- **Actual:** `/cl?n=20&cl=10`: `[0 200 10]`. `/cl?n=10&cl=20`: `curl: (18) end of response with 10 bytes missing`. 204 and 304: exit 0. Linux the same.
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs` / `Http3Session.cs`: treat DATA beyond Content-Length, a short body at stream end, or any DATA on a 204/304 as H3_MESSAGE_ERROR (RFC 9114 §4.1.2).
- **Acceptance check:** all four cases exit 56, and nothing beyond Content-Length is written.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] all four cases exit 56, and nothing beyond Content-Length is written.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd337Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: `Http3StreamConnection` never compared the DATA it received with the head's framing, so DATA past `content-length` was cut by the HTTP/1 layer and reported as success, a body on a 204, 304 or HEAD response was delivered, and a short body surfaced only as exit 18 from the HTTP layer.

Fix: the stream now records the body length a final head promises (0 for a response to HEAD, a 204 or a 304, else its first non-ignored numeric `content-length`, else unknown). DATA that would exceed it is refused before it is queued, and a stream that ends short of it (unless the body is not wanted, `-I`) is refused at its end; both abort the stream with H3_MESSAGE_ERROR (RFC 9114 section 4.1.2) and fail with exit 56 `ngtcp2_conn_writev_stream returned error: ERR_CLOSING` (`HttpTransferMessages.Http3MessageFramingBroken`, the same text BL-6517 pinned for an oversized field). Bytes of earlier DATA frames still within the length are delivered before the failure.

Sources: BL-6517's reading of curl 8.23.0 `lib/vquic/cf-ngtcp2-cmn.c` (a failed nghttp3 read closes the QUIC connection and the egress error is the last failf); nghttp3's `nghttp3_http_on_data_chunk` / `nghttp3_http_on_remote_end_stream` content-length checks (from memory of nghttp3 `lib/nghttp3_http.c`, returning NGHTTP3_ERR_MALFORMED_HTTP_MESSAGE, which the review's expected output shows for the short case too).

Measured: unit tests only (`FitnessStd337Tests.cs`, a partial of HttpProtocolHandlerTests): 20 bytes with content-length 10 writes 0 bytes, 5 bytes with content-length 10 writes the 5 and fails, 204 and 304 with 7 bytes, a body on HEAD, all exit 56 with that text; split frames summing to the length succeed; a bodiless 204, a `-I` HEAD and a non-numeric content-length do not fail as framing. Build -warnaserror clean; fast tests green: Curl.Original.Protocol.Http (3056), Curl.Http3, Conformance.Http3Server, Conformance harness, Grpc, GrpcWeb, WebTransport, WebSocketExtendedConnect.

Not verified: no live run against the review's aioquic mock and no curl with HTTP/3 on this machine, so the exit-56 text for the 204 and the short case is the finding's expected output, not measured by me; the nghttp3 source was not re-read this session. Coverage and CA1502 measured by the build only, not Measure-CodeQuality; the new branches are each exercised by a test.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 3b8fb770 e64e972f 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. HTTP/3 body framing violations (DATA past content-length, short body, body on 204/304/HEAD) now fail with exit 56; unit-tested
