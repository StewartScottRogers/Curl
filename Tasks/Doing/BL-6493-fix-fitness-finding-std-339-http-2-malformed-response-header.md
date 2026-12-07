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
completed:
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

- [ ] every case exits 92 with curl 8.23.0's text.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd339Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 41787279 6474e4fe 06ae493a efc6e1b7.
