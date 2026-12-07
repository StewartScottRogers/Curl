---
id: BL-6517
title: Fix fitness finding STD-362: HTTP/2 and HTTP/3 accept flood and oversized inputs that curl refuses
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http3Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpTransferMessages.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd362Tests.cs]
requirement: none
created: 2026-12-07
completed:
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

- [ ] the four cases exit with curl's codes and messages.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd362Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: febff2e4 7b0cebcb 06ae493a efc6e1b7.
