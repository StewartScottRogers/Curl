---
id: BL-7048
title: Fix fitness findings STD-565, STD-569, STD-570, STD-571: HTTP/2 upgrade HEAD, frame validation, dropped header fields and timeout counters
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Wire/Http2/Curl.Http2.UnitLibrary/Http2Connection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3StreamConnection.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-23
---
# BL-7048 — Fix fitness findings STD-565, STD-569, STD-570, STD-571: HTTP/2 upgrade HEAD, frame validation, dropped header fields and timeout counters

## Goal

Findings STD-565, STD-569, STD-570, STD-571 from the outside fitness review of 2026-12-21T1902 no longer reproduce. They are one task because each is a small, Low difference in a related area (Stewart, 2026-12-10: merge the Low findings into clusters).

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### STD-565: `--http2` upgrade with `-I` fails when the server sends body DATA

- **Severity / confidence:** Low / Confirmed. **Area:** h2c upgrade. **Platform:** Windows and Linux.
- **Set-up:** mock that accepts the `Upgrade: h2c` HEAD request, then sends HEADERS 200 and DATA `ok\n` with END_STREAM on stream 1.
- **Repro:** `curl -sS -m 5 --http2 -I -w "[%{http_code} %{exitcode}]\n" http://127.0.0.1:P/`
- **Expected:** `[200 0]`.
- **Actual:** `[200 92]`, stderr `[HTTP2] [1] received invalid frame: FRAME[DATA, len=3, eos=1, padlen=0], error -505: Protocol error`.
- **Likely source:** `Http2StreamConnection.cs`, HEAD handling on the upgraded stream.
- **Acceptance check:** the repro exits 0. `--http2-prior-knowledge -I` must stay as it is; it already matches.

### STD-569: HTTP/2 validation differs from curl's nghttp2 in several malformed cases

- **Severity / confidence:** Low / Confirmed. **Area:** HTTP/2. **Platform:** Windows and Linux.
- **Repro:** `curl -sS -m 5 --http2-prior-knowledge -D head.txt http://127.0.0.1:P/`

| Mock behaviour | curl | Port |
|---|---|---|
| `content-length` in a 103 | 92, `Invalid HTTP header field was received: frame type: 1, stream: 1, name: [content-length], value: [9]` | 0 |
| `content-length` in trailers | 92 | 0 |
| 204 with a non-zero `content-length` | 92, header-field text | 92, DATA-frame text |
| Second GOAWAY with a higher last ID; unexpected SETTINGS ACK; SETTINGS_ENABLE_CONNECT_PROTOCOL = 2 | 16 | 0 |
| PRIORITY that depends on itself | 0 | 16 |
| TCP close after HEADERS 200, no body and no length | 16, `Error in the HTTP2 framing layer` | 18, `Transferred a partial file`; with `-I` 0 |
| DATA frame cut off by a close after 3 bytes | the 3 bytes are written | nothing written |

- **Likely source:** `Http2Connection.cs` and `Http2StreamConnection.cs`. A port comment on the close case cites BL-5468.
- **Acceptance check:** each row gives curl's exit code.

### STD-570: Header fields curl drops are written to the output, and trailer bytes are not counted

- **Severity / confidence:** Low / Confirmed. **Area:** HTTP/2 and HTTP/3. **Platform:** Windows and Linux.
- **Repro:** `curl -sSk -m 4 --http3-only -D head.txt -w "%{size_header}\n" https://127.0.0.1:P/`; for HTTP/2 use `--http2-prior-knowledge http://127.0.0.1:P/`.
- **Expected and actual:**
  - Header values holding byte 0x01 or 0x7F: curl drops the field, the port writes the raw byte to `head.txt` (h2 and h3).
  - HTTP/3 values with a leading or trailing space: curl drops the field, the port writes it.
  - `content-length: 0` on a 204: curl drops it, the port writes it. Over HTTP/3 the same happens to `content-length` in a 103 or in trailers.
  - Trailers: `%{size_header}` is 50 in curl and 34 in the port for the same response.
- **Likely source:** field-value validation shared by the HTTP/2 and HTTP/3 head readers. ADR-0890 covers only CR, LF and NUL.
- **Acceptance check:** `head.txt` and `%{size_header}` match curl for these responses.

### STD-571: Transfer counters are wrong at an `-m` timeout over HTTP/2 and HTTP/3

- **Severity / confidence:** Low / Confirmed. **Area:** `--limit-rate`, uploads. **Platform:** Windows and Linux.
- **Repro 1:** `curl -sS -m 3 --http2-prior-knowledge --limit-rate 1K -o out -w "%{size_download}\n" http://127.0.0.1:P/300000-byte-file`
  - Expected: the message and the counter agree (curl: `8192 out of 300000 bytes received` and `8192`).
  - Actual: `with 0 out of 300000 bytes received`, while `%{size_download}` is 16384 (6916 over HTTP/3).
- **Repro 2:** upload 1 MB with `--data-binary @file -m 2` to an h2c server that never opens the window. `-w "%{size_upload} %{size_request}\n"`
  - Expected: `130914 131072`. Actual: `0 158`.
- **Likely source:** progress reporting in `Http2StreamConnection` / `Http3StreamConnection`.
- **Acceptance check:** the byte count in the message equals `%{size_download}`, and `%{size_upload}` is not 0 in repro 2.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-565's acceptance check holds on the platforms it names.
- [x] STD-569's acceptance check holds on the platforms it names.
- [x] STD-570's acceptance check holds on the platforms it names.
- [x] STD-571's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

All four reproduced. Measured with curl 8.24.0 (`Record-CurlExchange.ps1`, whose `-Http2Frames` took raw bytes for this; `-Http3Frames` now keeps a value's leading space). Decisions in ADR-1779.

- STD-565: the h2c-upgraded stream now takes `-I`'s "body not wanted" flag.
- STD-569: fixed in `Http2Connection` (GOAWAY raising the last stream, SETTINGS acknowledgement with none outstanding, ENABLE_CONNECT_PROTOCOL, PRIORITY self-dependency, cut DATA frame), `Http2ResponseHead` (content-length in 1xx and trailers) and `Http2StreamConnection` (close before any body byte is 16, `-I` included, which replaces BL-5468's close-ends-the-response rule).
- STD-570: control characters dropped over HTTP/2 and HTTP/3; outer blanks and content-length in 1xx/trailers dropped over HTTP/3; stream trailers counted in `%{size_header}`.
- STD-571: the HTTP handler's `-m` failure counts a download write still under way, and an upload piece a stream still holds (up to curl's 128 KiB less the head), so `curl.exe` gives 16384/16384 and `130920 131072` as curl does. Checked against a scripted h2 server.
- Widened beyond `touches`: `Http2FrameCodec`, `Http2FramePayloadParser`, new `Http2TruncatedFrameException`, `Http2ResponseHead`, `Http2Session`, `HttpH2cUpgradeConnection`, the body reader and writer, `HttpProtocolHandler.TransferFailures`.

## Log

- 2026-12-21: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 5d32a537 2f74a60a 758de7ae 0c460982 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51375791079 passed
