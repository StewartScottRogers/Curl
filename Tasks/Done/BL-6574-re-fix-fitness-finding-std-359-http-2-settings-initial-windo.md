---
id: BL-6574
title: Re-fix fitness finding STD-359: HTTP/2 SETTINGS_INITIAL_WINDOW_SIZE = 2^31 is reported as PROTOCOL_ERROR; curl 8.23.0 reports FLOW_CONTROL_ERROR
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Http2/Curl.Http2.UnitLibrary/Http2Settings.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd359Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6574 — Re-fix fitness finding STD-359: HTTP/2 SETTINGS_INITIAL_WINDOW_SIZE = 2^31 is reported as PROTOCOL_ERROR; curl 8.23.0 reports FLOW_CONTROL_ERROR

## Goal

STD-359 from the outside fitness review of 2026-12-08T2149 still reproduces only in part: an earlier task fixed the rest, and only what the finding's Status line says is left is to be fixed: HTTP/2 SETTINGS_INITIAL_WINDOW_SIZE = 2^31 is reported as PROTOCOL_ERROR; curl 8.23.0 reports FLOW_CONTROL_ERROR. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-359`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Already partly worked by an earlier task: search `Tasks/Done` for `STD-359` and read its Notes before starting; do not redo what it fixed.

The finding, verbatim:

- **Severity:** Low (message text) · **Confidence:** Confirmed (3 of 3 runs) · **Area:** HTTP/2
- **Status:** `/rst` (`HTTP/2 stream 1 reset by server (error 0x2 INTERNAL_ERROR)`), `/rsthead` (`error 0xb ENHANCE_YOUR_CALM`) and the window-overflow case (FLOW_CONTROL_ERROR) now match. **Correction:** the last report gave PROTOCOL_ERROR as the expected text for this case; that was wrong.
- **Server:** a raw-frame HTTP/2 mock whose SETTINGS frame carries `SETTINGS_INITIAL_WINDOW_SIZE` = 2147483648.
- **Repro:** `curl -sS -m 10 --http2-prior-knowledge http://127.0.0.1:<p>/ -o NUL -w "[%{exitcode}]\n"`
- **Expected (curl 8.23.0, byo-curl; RFC 9113 §6.5.2 requires FLOW_CONTROL_ERROR):** `curl: (16) nghttp2 shuts down connection with error 3: FLOW_CONTROL_ERROR`, exit 16.
- **Actual (.NET):** `curl: (16) nghttp2 shuts down connection with error 1: PROTOCOL_ERROR`, exit 16.
- **Likely location:** `Wire/Http2/.../Http2Settings.cs:72` already throws FlowControlError; the mapping from that exception to the error text is the likely culprit.
- **Acceptance check:** the repro prints `error 3: FLOW_CONTROL_ERROR` and exits 16.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `error 3: FLOW_CONTROL_ERROR` and exits 16.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd359Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: BL-6514 (ADR-1560) added `ShutdownErrorCodeOf` in `Http2StreamConnection`, which rewrote the FLOW_CONTROL_ERROR of a SETTINGS INITIAL_WINDOW_SIZE above 2^31 - 1 to PROTOCOL_ERROR, following the review's wrong expectation. Fix: removed it; the shutdown text uses the error's own code (FLOW_CONTROL_ERROR, `Http2Settings` already throws it). `FitnessStd359Tests` case renamed and now pins `error 3: FLOW_CONTROL_ERROR`; ADR-1560 amended in place (no new ADR). Http unit tests 3093 pass, build clean.

Not verified: no live curl 8.23.0 with nghttp2 or Linux run; text is the finding's and RFC 9113 6.5.2.


## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 895f1663 1ebeb284 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. SETTINGS INITIAL_WINDOW_SIZE 2^31 now reports FLOW_CONTROL_ERROR
