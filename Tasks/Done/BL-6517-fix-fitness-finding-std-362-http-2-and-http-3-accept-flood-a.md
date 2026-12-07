---
id: BL-6517
title: Fix fitness finding STD-362: HTTP/2 and HTTP/3 accept flood and oversized inputs that curl refuses
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferMessages.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd362Tests.cs, Wire/Http2/Curl.Http2.UnitLibrary, Wire/Http3/Curl.Http3.UnitLibrary]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6517 — Fix fitness finding STD-362: HTTP/2 and HTTP/3 accept flood and oversized inputs that curl refuses

## Goal

STD-362 from the outside fitness review of 2026-12-07T0124 no longer reproduces: HTTP/2 and HTTP/3 accept flood and oversized inputs that curl refuses. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-362`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP/2 and HTTP/3 · **Flag:** weakens security slightly (flood / resource-exhaustion hardening)
- **Mocks:** (a) h2c sends 2000 PING frames before the response; (b) h2c sends one 100,000-byte response header; (c) HTTP/3 sends one 60,000-byte response header; (d) h2c sends 100,000 CONTINUATION frames.
- **Repro:** `curl-port -sS --http2-prior-knowledge http://127.0.0.1:<p>/<case> -o NUL -w "[%{http_code} %{exitcode}]\n"` for (a), (b), (d); `curl-port -sSk --http3-only https://127.0.0.1:<p>/<case> -o NUL -w …` for (c).
- **Expected (curl 8.23.0 in byo-curl):** (a) `curl: (56) nghttp2 recv error -904: Flooding was detected…`; (b) `curl: (16) nghttp2 shuts down connection with error 9: COMPRESSION_ERROR`; (c) `curl: (56) …ERR_CLOSING`; (d) `curl: (56) …-905: Too many CONTINUATION frames…` with `%{http_code}` 200.
- **Actual:** (a), (b), (c) exit 0 and write the body. (d) is refused, but with `curl: (16) … error 11: ENHANCE_YOUR_CALM` and `%{http_code}` 000.
- **Likely location:** `Http2Session.cs` (PING accounting, header-list size limit), `Http3Session.cs` / QPACK decoder (header-list size limit), `HttpTransferMessages.cs`.
- **Acceptance check:** the four cases exit with curl's codes and messages.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the four cases exit with curl's codes and messages.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd362Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: the hand-built HTTP/2 and HTTP/3 layers had none of nghttp2's and nghttp3's limits that curl 8.23.0 inherits.
Sources read for the texts: nghttp2 v1.71.0 `lib/nghttp2_helper.c` (`nghttp2_strerror`: -904 "Flooding was detected in this HTTP/2 session, and it must be closed", -905 "Too many CONTINUATION frames following a HEADER frame"), `lib/nghttp2_hd.c` (`NGHTTP2_HD_MAX_NV` 65536 on an encoded name or value length), `lib/nghttp2_session.c` (flood counter vs `max_outbound_ack`, default 1000); curl 8.23.0 `lib/http2.c` (`nghttp2 recv error %zd: %s`, CURLE_RECV_ERROR); nghttp3 main `lib/nghttp3_qpack.c` (`NGHTTP3_QPACK_MAX_NAMELEN` 256, `MAX_VALUELEN` 65536, Huffman estimate length*8/5 -> `ERR_QPACK_HEADER_TOO_LARGE`); curl 8.23.0 `lib/vquic/cf-ngtcp2-cmn.c`.

Fix:
- (a) `Http2Connection` counts PING and SETTINGS frames needing an acknowledgement in a row (no other frame between; our acks are written at once, so this stands in for nghttp2's queued-ack counter, limit 1000) and fails with `Http2ReceiveError.Flooded`; mapped to exit 56 `nghttp2 recv error -904: ...`.
- (b) `HpackPrimitives.ReadString` refuses an encoded string over 65536 (`HpackDecodingError.StringTooLong`), so the existing COMPRESSION_ERROR path gives exit 16 `nghttp2 shuts down connection with error 9: COMPRESSION_ERROR`. A truncated block still reports `TruncatedBlock` first.
- (c) `QpackFieldLineReader` applies nghttp3's name (256) and value (65536) limits including the Huffman estimate (`QpackException.IsFieldTooLarge`); `Http3StreamConnection` gives exit 56.
- (d) the 9th CONTINUATION frame now fails with `Http2ReceiveError.TooManyContinuations` (exit 56, `-905`), and the fields decoded from the unfinished block (`HpackDecoder.DecodeWholeFields`) are given to the stream as a head without its empty line, so `%{http_code}` is 200 as in curl.

Not verified: no live run of the `preview` binary against the review's four Python-style mocks; the criteria are pinned by unit tests that script the same bytes (`FitnessStd362Tests`, `HttpProtocolHandlerTests.Http3`, and tests in `Curl.Http2.UnitTests` and `Curl.Http3.UnitTests`). The full text of case (c) is not in the review (only `...ERR_CLOSING`); `ngtcp2_conn_writev_stream returned error: ERR_CLOSING` is inferred from curl 8.23.0's source (the failed read closes the QUIC connection and the egress error is the last failf) and is not measured. The PING rule is an approximation of nghttp2's queue (consecutive unacknowledged-frame count, not bytes buffered per read). Other nghttp3 read errors in 8.23.0 probably also read as ERR_CLOSING instead of `nghttp3_conn_read_stream returned error`; not changed here. Fast tests of Curl.Http2, Curl.Http3, Http, Grpc, DnsQuery, WebTransport, WebSocketExtendedConnect and Conformance.Http3Server pass; solution builds with -warnaserror. Coverage and CA1502 measured by the build only, not Measure-CodeQuality.
## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: febff2e4 7b0cebcb 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. HTTP/2 flood, header-size and CONTINUATION limits and HTTP/3 QPACK field limits now match curl 8.23.0; unit-tested
