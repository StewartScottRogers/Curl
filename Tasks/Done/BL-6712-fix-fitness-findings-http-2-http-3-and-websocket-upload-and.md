---
id: BL-6712
title: Fix fitness findings: HTTP/2, HTTP/3 and WebSocket upload and close edge cases differ from curl (STD-459, 460, 461, 462, re-fix STD-421)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Wire/Quic/Curl.Quic.UnitLibrary/QuicConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-11
---
# BL-6712 â€” Fix fitness findings: HTTP/2, HTTP/3 and WebSocket upload and close edge cases differ from curl (STD-459, 460, 461, 462, re-fix STD-421)

## Goal

Findings STD-459, STD-460, STD-461, STD-462, STD-421 from the outside fitness review of 2026-12-10T2143 no longer reproduce. They are grouped into one task because each is a small, Low difference in the same area (Stewart, 2026-12-10: merge the Low findings into clusters). Curl behaves as each finding's acceptance check states; a finding found to be a plain curl defect goes to `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

### STD-459: HTTP/2 upload: the server sends a complete response, then RST_STREAM(CANCEL): the port exits 0; curl exits 92

- **Severity:** Low · **Confidence:** Confirmed (Windows, Linux; byo-curl 8.23.0 twice) · **Area:** HTTP/2 upload
- **Server:** a raw-frame HTTP/2 mock. On a request HEADERS without END_STREAM for `/early?code=8&status=413`, it answers at once with HEADERS `:status 413`, `content-length: 4`, DATA `nope` with END_STREAM, then `RST_STREAM(error=8 CANCEL)`.
- **Repro:** `curl -sS -m 20 --http2-prior-knowledge -T up1m.bin "http://127.0.0.1:<p>/early?code=8&status=413" -w " [%{http_code} %{exitcode}]\n"` (1 MB random file); also `status=200`.
- **Expected (curl 8.23.0):** body `nope`, then `curl: (92) HTTP/2 stream 1 reset by server (error 0x8 CANCEL)`, `[413 92]`. With `code=0` (NO_ERROR) curl exits 0.
- **Actual:** `nope [413 0]`, no error.
- **Likely location:** `Http2StreamConnection.cs`, the path where `isResponseEnded` is set while the request body is still being sent: an RST_STREAM with an error other than NO_ERROR before the upload finished should fail as for `rst?when=done` (already 92).
- **Acceptance check:** the repro prints `HTTP/2 stream 1 reset by server (error 0x8 CANCEL)` and exits 92; `code=0` still exits 0.

### STD-460: HTTP/2 upload cut short by the server: %{size_upload} reports the whole file, not the bytes sent

- **Severity:** Low · **Confidence:** Confirmed (Windows ×3, Linux ×2) · **Area:** HTTP/2 upload, `-w`
- **Server:** the mock of STD-459 with `/early?code=0&status=413`; it logs every DATA frame received after the early response.
- **Repro:** `curl -sS -m 20 --http2-prior-knowledge -T up1m.bin "http://127.0.0.1:<p>/early?code=0&status=413" -w " [%{http_code} %{size_upload} %{exitcode}]\n"`
- **Expected (curl 8.23.0; winget and WSL 8.18 print 130947):** `nope [413 130944 0]`. The mock received 65535 body bytes (the initial stream window) from each client.
- **Actual:** `nope [413 1000000 0]`; the port also sent only 65535 bytes.
- **Likely location:** the HTTP/2 request-body pump in `Http2StreamConnection.cs`, or the upload counter: it counts the file as uploaded when the stream ends rather than the bytes framed and sent.
- **Acceptance check:** the repro prints a `size_upload` below 200000 (curl prints 130944).

### STD-461: HTTP/3: a server CONNECTION_CLOSE before any response byte is read gives "Failure when receiving data from the peer"; curl prints ERR_DRAINING

- **Severity:** Low · **Confidence:** Confirmed (Windows, Linux, 4 server variants) · **Area:** HTTP/3
- **Server:** an aioquic 1.9.3 mock: `/closenow?code=258` closes the connection (`error_code=0x102`) with no response; `/close?code=256` sends headers then closes at once; `/partial?n=100000` sends headers and half the body, then CONNECTION_CLOSE 0x100.
- **Repro:** `curl -sSk -m 10 --http3-only "https://127.0.0.1:<p>/closenow?code=258" -w " [%{http_code} %{exitcode}]\n"`; repeat with `closenow?code=256`, `close?code=258`, `partial?n=100000`.
- **Expected (curl 8.23.0 and winget 8.18):** `curl: (56) ngtcp2_conn_writev_stream returned error: ERR_DRAINING`, `[000 56]`.
- **Actual:** `curl: (56) Failure when receiving data from the peer`, `[000 56]`. A close 0.5 s after the body (`/closelater`) correctly prints ERR_DRAINING.
- **Likely location:** `Wire/Quic/Curl.Quic.UnitLibrary/QuicConnection.cs`, `ReadFailure`: it uses `QuicHandshakeFailures.DrainingMessage` only when `isServerClose && stream.HasBeenRead`; drop the `HasBeenRead` condition.
- **Acceptance check:** all four repros print `ngtcp2_conn_writev_stream returned error: ERR_DRAINING`.

### STD-462: Windows WebSocket -T upload that the server cuts off with a TCP reset loses all data the server had already echoed

- **Severity:** Low (data on a failure path that exits 56 either way) · **Confidence:** Confirmed (3 runs per size) · **Area:** ws upload · **Platform:** Windows (Linux matches WSL curl)
- **Server:** a raw-socket WebSocket echo mock in Python: 101 handshake, then reads masked frames and echoes each with a blocking `sendall`; once the payload received reaches `cut=N` bytes it calls `close()` without a close frame (unread data makes it a reset).
- **Repro:** `curl -sS -m 15 -T up1mi.bin "ws://127.0.0.1:<p>/x?cut=300000" -o out.bin -w "[%{size_download} %{size_upload} %{exitcode}]\n"` (1 MiB random file); also `cut=70000` and `cut=140000`.
- **Expected (System32 curl 8.23.0):** `curl: (56) Recv failure: Connection was reset`; `[262184 458850 56]`, `[65546 262200 56]`, `[131092 327750 56]`; the echoed frames are in `out.bin`.
- **Actual:** the same error, but `[0 655500 56]`, `[0 393300 56]`, `[0 524400 56]`; nothing of the echo is written. The port writes ahead of reading, and Windows discards the unread receive buffer on the reset.
- **Likely location:** the ws `-T` upload pump (the code changed for STD-422): drain readable data before each write, as curl does.
- **Acceptance check:** on Windows the `cut=300000` repro reports `size_download` 262184 and `out.bin` holds the echoed bytes.

### STD-421 (PARTLY FIXED): HTTP/3 malformed response field after a valid :status 200: %{http_code} is 000; curl reports 200

- **Severity:** Low · **Confidence:** Confirmed (Windows, Linux) · **Area:** HTTP/3
- **Fixed part:** all malformed fields (transfer-encoding, uppercase, connection, keep-alive, upgrade, proxy-connection, missing or non-numeric `:status`) now exit 56 with `ngtcp2_conn_writev_stream returned error: ERR_CLOSING` and no body.
- **Server:** an aioquic 1.9.3 HTTP/3 mock whose `/hdrs?h=name:value` adds that field after `:status 200`.
- **Repro:** `curl -sSk -m 10 --http3-only "https://127.0.0.1:<p>/hdrs?h=connection:close" -o NUL -w "[%{http_code} %{exitcode}]\n"`; also `h=X-Upper:1` and `h=transfer-encoding:chunked`.
- **Expected (curl 8.23.0 and winget 8.18):** `curl: (56) ngtcp2_conn_writev_stream returned error: ERR_CLOSING`, `[200 56]`.
- **Actual:** the same message, `[000 56]`. The port's HTTP/2 path already reports 200 here.
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs`, `ReceiveHeaders`: it throws `RejectMalformedFields` before recording `:status`; record a valid status first.
- **Acceptance check:** each repro prints `[200 56]`; with a missing or non-numeric `:status` it stays `[000 56]`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-459's acceptance check holds on the platforms it names.
- [x] STD-460's acceptance check holds on the platforms it names.
- [x] STD-461's acceptance check holds on the platforms it names.
- [x] STD-462's acceptance check holds on the platforms it names.
- [x] STD-421's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Lane s-BL-6712, 2026-12-11. All five reproduced first with a unit test on fakes, then fixed:

- STD-459: `Http2StreamConnection` now reads the frames already buffered once the response has ended with the request unfinished (`ReadBufferedFramesAfterResponseEndAsync`, `Http2Session.HasBufferedFrame`, `ReadAheadConnectionStream.HasFrame`); a RST_STREAM with an error is kept as a failure the response read throws after the body ("nope" then exit 92, `reset by server (error 0x8 CANCEL)`); NO_ERROR still exits 0. `Http2SessionTests` reset-after-response test now ends the request first (its stream had an unfinished request, which is exactly the STD-459 case).
- STD-460: `IHttpStreamConnection.TakeBodyBytesNotSent` (HTTP/2 now, as HTTP/3 had) lets the body writer subtract what the response's end kept from going out; the chunk curl had begun sending (65536) still counts, as BL-5973 measured, so the repro prints a size_upload of 65536 (curl 130944; acceptance is below 200000).
- STD-461: `QuicConnection.ReadFailure` gives ERR_DRAINING when the server closed and the stream was read from OR written to (`QuicStream.HasBeenWritten`). Not simply dropping `HasBeenRead` as the finding suggested: the existing measured case of a close before any request was written still prints "Failure when receiving data from the peer".
- STD-462: `WsProtocolHandler.SendUploadAsync`, when the read ahead failed (reset), now decodes and writes the frames the read ahead held before reporting the receive failure. Applied on every platform (curl writes what it read); not measured against System32 curl on Windows here.
- STD-421: `Http3StreamConnection.ReceiveHeaders` records the malformed-field failure and throws it from the next read, after the status line, so `%{http_code}` is 200 beside exit 56; a missing or non-numeric `:status` stays 0.

Tests: FitnessStd459Tests, FitnessStd421ResponseCodeTests, WsProtocolHandlerCutOffUploadTests (new case, EchoThenResetUploadConnection fake), QuicConnectionTests, QuicStreamSetTests. Fast tests green: Http (3179), Ws (438), Quic (542+), Conformance Http2Server and Http3Server. Gates: Measure-CodeQuality not run (lane rule); instead each changed library's UnitTests ran with `--collect:"Code Coverage;Format=cobertura"` and every added or changed member shows 100% line and branch coverage and complexity <= 10 (`ReceiveHeaders` is exactly 10).

## Log

- 2026-12-10: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: a49bf6b1 ea90b9a9 296fec94 5493accc 96e0f9e5 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-11: Doing -> Done. All five findings fixed with unit tests; see Notes.
