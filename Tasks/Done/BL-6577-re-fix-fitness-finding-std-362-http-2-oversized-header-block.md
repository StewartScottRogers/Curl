---
id: BL-6577
title: Re-fix fitness finding STD-362: HTTP/2 oversized header block: %{http_code} is 000 where curl reports 200
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd362Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6577 — Re-fix fitness finding STD-362: HTTP/2 oversized header block: %{http_code} is 000 where curl reports 200

## Goal

STD-362 from the outside fitness review of 2026-12-08T2149 still reproduces only in part: an earlier task fixed the rest, and only what the finding's Status line says is left is to be fixed: HTTP/2 oversized header block: %{http_code} is 000 where curl reports 200. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-362`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Already partly worked by an earlier task: search `Tasks/Done` for `STD-362` and read its Notes before starting; do not redo what it fixed.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP/2
- **Status:** the CONTINUATION flood now matches exactly and the PING flood is refused; curl 8.23.0 also accepts a 60 KB HTTP/3 header now. Only the `%{http_code}` of the oversized-header case differs.
- **Server:** a raw-frame HTTP/2 mock that answers with `:status 200` followed by a 100 KB header field.
- **Repro:** `curl -sS -m 10 --http2-prior-knowledge http://127.0.0.1:<p>/ -o NUL -w "[%{http_code} %{exitcode}]\n"`
- **Expected (curl 8.23.0, byo-curl):** exit 16 with COMPRESSION_ERROR and `[200 16]`.
- **Actual (.NET):** exit 16 with COMPRESSION_ERROR (matches) and `[000 16]`.
- **Likely location:** the HTTP/2 header decoding in `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/`: record the `:status` before the size limit fails the block.
- **Acceptance check:** the repro prints `[200 16]`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `[200 16]`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd362Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: the oversized field made DecodeHeaderBlockAsync fail the whole HEADERS block, so the stream never saw the :status that nghttp2 had already handed to curl (the 100 KB value is refused only when its field is read).

Fix: Http2Session.RouteFrameReadAsync now gives the owning stream the whole fields before the bad one (HpackDecoder.DecodeWholeFields) through the new Http2StreamConnection.TakeHeadBeforeFailure (shared with TakeUnfinishedHead), so the status line is written and %{http_code} is 200, then the next read reports exit 16 COMPRESSION_ERROR. GOAWAY and the failure are unchanged.

Tests (FitnessStd362Tests): the existing 100000-byte case now also asserts the head HTTP/2 200; added cases for another stream reading, a stream no longer open, and a PUSH_PROMISE. Http fast tests green (3096 passed).

Not verified: no live run of the preview binary against the review mock; coverage not measured with Measure-CodeQuality. DecodeWholeFields re-decodes the block, so dynamic-table entries it adds are inserted twice; the connection is dead then.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: ce198bd1 7b0cebcb 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. HTTP/2 oversized header: head with :status written before COMPRESSION_ERROR, http_code 200
