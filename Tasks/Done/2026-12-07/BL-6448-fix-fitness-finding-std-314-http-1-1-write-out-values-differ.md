---
id: BL-6448
title: Fix fitness finding STD-314: HTTP/1.1 write-out values differ for chunked trailers and for two malformed status responses
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6448 — Fix fitness finding STD-314: HTTP/1.1 write-out values differ for chunked trailers and for two malformed status responses

## Goal

STD-314 from the outside fitness review of 2026-12-05T1410 no longer reproduces: HTTP/1.1 write-out values differ for chunked trailers and for two malformed status responses. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-314`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs each, Linux 1, byo-curl 8.23.0) · **Area:** `-w`, HTTP/1.1, both builds
- **Mocks (each answers any request with the raw bytes):**
  - (a) `HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n4;ext=1\r\nbody\r\n0;x\r\nTrail: y\r\n\r\n`
  - (b) `HTTP/1.1 200 OK\rContent-Length: 4\r\r\nbody` (bare CR in the head)
  - (c) `\r\n\r\nHTTP/1.1 200 OK\r\nContent-Length: 4\r\n\r\nbody` (leading empty lines)
- **Repro:** `curl-port -sS -o out -w "[%{http_code} %{exitcode} %{size_download} %{size_header} %{num_headers}]\n" http://127.0.0.1:P/` against each mock.
- **Expected (System32 curl 8.23.0, byo-curl 8.23.0):** (a) `[200 0 4 57 1]` (the 10-byte trailer counts in `size_header`); (b) `[200 8 0 0 0]` with `curl: (8)`; (c) `[000 1 0 2 0]`.
- **Actual:** (a) `[200 0 4 47 1]`; (b) `[000 8 0 0 0]`; (c) `[000 1 0 0 0]`. Exit codes and stderr match.
- **Likely location:** the HTTP/1.1 response reader in `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/`: trailer bytes are not added to the header-size counter; the status code is not recorded before the bare-CR error; skipped leading CRLFs are not counted.
- **Acceptance check:** the three repros print `[200 0 4 57 1]`, `[200 8 0 0 0]` and `[000 1 0 2 0]`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the three repros print `[200 0 4 57 1]`, `[200 8 0 0 0]` and `[000 1 0 2 0]`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): the fixed library's own `.UnitTests` project (it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause, three parts in the HTTP/1.1 reader and report (measured with System32 curl 8.23.0 through Record-CurlExchange.ps1; the default curl there is Git's 8.22, which gives 47 for (a)):
- (a) `Report()` added only the head's bytes to `HeaderSize`; it now adds the chunked trailer lines (`body.TrailerBytes`) as well, which curl counts. `--raw` keeps none (its decoder keeps no trailers). This also corrected an existing test that pinned 72 for a 100 + chunked + trailer reply; curl 8.23.0 gives 86.
- (b) `HttpLine.RefuseCarriageReturn` threw before the parsed status line was attached; `RefuseCarriageReturnAfter` in `HttpResponseHeadReader` now carries it, so `%{http_code}` is 200 with exit 8.
- (c) the empty lines read before bytes refused as HTTP/0.9 were put in `HeadBytesBeforeFailure` but dropped from the report when no status line existed; `WithEmptyLinesBeforeHttp09Refusal` counts them (2).
Rebuilt `Curl.Console` and ran the three repros: `[200 0 4 57 1]`, `[200 8 0 0 0]` (stderr `curl: (8) Carriage return found in header`), `[000 1 0 2 0]`.
Not verified: Linux and byo-curl 8.23.0 (not run here); a one-byte-at-a-time arrival of (c) gives 0, since the CR alone already cannot begin `HTTP/`, how curl counts that was not measured. HTTP/2 and HTTP/3 trailers are not added to the header size.
## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 709c9e4e 16b9eb36 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. All three STD-314 repros match curl 8.23.0: trailers counted in size_header, code kept on bare-CR status, leading empty line counted.
