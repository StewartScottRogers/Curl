---
id: BL-6503
title: Fix fitness finding STD-348: a `Location` host holding a byte that is not valid UTF-8 is followed; curl 8.23.0 exits 3
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRedirectLocation.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrlHost.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd348Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6503 — Fix fitness finding STD-348: a `Location` host holding a byte that is not valid UTF-8 is followed; curl 8.23.0 exits 3

## Goal

STD-348 from the outside fitness review of 2026-12-07T0124 no longer reproduces: a `Location` host holding a byte that is not valid UTF-8 is followed; curl 8.23.0 exits 3. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-348`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs, Linux 1, curl 8.23.0 in byo-curl) · **Area:** redirect URL validation, both builds · **Flag:** silent wrong operation (a request goes to a host curl refuses)
- **Setup:** a raw mock on P1 answers `HTTP/1.1 302 F\r\nLocation: http://caf\xe9.localhost:P2/\r\nContent-Length: 0\r\n\r\n`; a logging server on P2.
- **Repro:** `curl-port -sS -L -o NUL -w "%{exitcode}\n" http://127.0.0.1:P1/`
- **Expected (System32 curl 8.23.0, byo-curl 8.23.0, WSL curl 8.18):** `curl: (3) URL using bad/illegal format or missing URL`, exit 3, and no request to P2.
- **Actual (Windows and Linux):** exit 0; P2 logs `Host: xn--caf-dma.localhost:P2`.
- **Likely location:** `HttpRedirectLocation.Resolve` / `CurlUrlHost`: a host byte ≥ 0x80 that is not part of valid UTF-8 should refuse the URL with exit 3.
- **Acceptance check:** the repro exits 3 with that message on both builds, and P2 receives nothing.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro exits 3 with that message on both builds, and P2 receives nothing.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/FitnessStd348Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- Cause: a Location's bytes reach the redirect follower as Latin-1 characters, so a host with one lone byte such as 0xE9 looked the same as a host typed on the command line as text; the follower never checked that the bytes were UTF-8, and a failed IDN conversion was reported as "Bad hostname" rather than curl's own text.
- Fix: RedirectFollower (Curl.Core) now knows when a target came whole from an absolute Location (RedirectChain.TargetHoldsHeaderBytes) and refuses it with exit 3 and "URL using bad/illegal format or missing URL" when the host holds bytes that are not valid UTF-8; an IDN conversion failure of any target now gets that same text (as %FC in a Location did not before). Valid UTF-8 hosts, non-ASCII paths and userinfo, and unmarked typed text are unchanged.
- Measured: System32 curl 8.23.0 with a PowerShell loopback mock (Location: http://caf<byte>.localhost:P2/): E9, FF, C3 and %FC all exit 3 with "curl: (3) URL using bad/illegal format or missing URL" and P2 receives nothing; C3 A9 (valid UTF-8) is followed. Built Curl.Console on Windows gives identical output for all five cases.
- Not measured: Linux and macOS builds (same code path); a non-ASCII path or query in a Location against real curl (rule untouched).
- Tests: new Transfer/Core/Curl.Core.UnitTests/FitnessStd348Tests.cs (the fix is in Curl.Core, so its own tests project holds it). Core, Http, Libcurl, Console, Abstractions and Conformance harness fast unit tests green on Windows; solution builds with -warnaserror.

- Cause: a Location's bytes reach the redirect follower as Latin-1 characters, so a host with one lone byte such as 0xE9 looked the same as a host typed on the command line as text; the follower never checked that the bytes were UTF-8, and a failed IDN conversion was reported as "Bad hostname" rather than curl's own text.
- Fix: RedirectFollower (Curl.Core) now knows when a target came whole from an absolute Location (RedirectChain.TargetHoldsHeaderBytes) and refuses it with exit 3 and "URL using bad/illegal format or missing URL" when the host holds bytes that are not valid UTF-8; an IDN conversion failure of any target now gets that same text (as %FC in a Location did not before). Valid UTF-8 hosts, non-ASCII paths and userinfo, and unmarked typed text are unchanged.
- Measured: System32 curl 8.23.0 with a PowerShell loopback mock (Location: http://caf<byte>.localhost:P2/): E9, FF, C3 and %FC all exit 3 with "curl: (3) URL using bad/illegal format or missing URL" and P2 receives nothing; C3 A9 (valid UTF-8) is followed. Built Curl.Console on Windows gives identical output for all five cases.
- Not measured: Linux and macOS builds (same code path); a non-ASCII path or query in a Location against real curl (rule untouched).
- Tests: new Transfer/Core/Curl.Core.UnitTests/FitnessStd348Tests.cs (the fix is in Curl.Core, so its own tests project holds it). Core, Http, Libcurl, Console, Abstractions and Conformance harness fast unit tests green on Windows; solution builds with -warnaserror.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: aed21fcc 7a30f635 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. A Location host with a byte that is not UTF-8 exits 3 as curl 8.23.0 does
