---
id: BL-6488
title: Fix fitness finding STD-334: Windows reads a non-ASCII host given as UTF-8 bytes (an absolute `Location`, or percent-encoded in any URL) as Windows-1252 and connects to a different host
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrlHost.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRedirectLocation.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/FitnessStd334Tests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6488 — Fix fitness finding STD-334: Windows reads a non-ASCII host given as UTF-8 bytes (an absolute `Location`, or percent-encoded in any URL) as Windows-1252 and connects to a different host

## Goal

STD-334 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Windows reads a non-ASCII host given as UTF-8 bytes (an absolute `Location`, or percent-encoded in any URL) as Windows-1252 and connects to a different host. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-334`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (4 runs on Windows; the Linux build and curl 8.23.0 in byo-curl are correct) · **Area:** URL host / IDN, Windows build · **Flag:** silent wrong operation (wrong host contacted)
- **Setup:** a raw mock on `127.0.0.1:P1` answers `HTTP/1.1 302 F\r\nLocation: http://b\xc3\xbccher.localhost:P2/p\r\nContent-Length: 0\r\n\r\n`; any request-logging HTTP server on `127.0.0.1:P2`.
- **Repro:**
  - `curl-port -sS -L -o NUL -w "%{url_effective}\n" http://127.0.0.1:P1/`, then read the `Host:` header P2 logs.
  - `curl-port -sS -o NUL "http://b%C3%BCcher.localhost:P2/d1"`
  - The same with `Location: http://b%C3%BCcher.localhost:P2/`, and with `€` (`\xe2\x82\xac.localhost`).
- **Expected (System32 curl 8.23.0; curl 8.23.0 in byo-curl; curl-port on Linux):** `Host: xn--bcher-kva.localhost:P2`; for `€`, `xn--lzg.localhost`.
- **Actual (Windows):** `Host: xn--b14cher-xwa2143e.localhost:P2` (the punycode of "bÃ¼cher"); for `€`, `xn--jba1iy21h`. Exit 0. `%{url_effective}` still shows `http://bücher.localhost:P2/p`, so nothing flags the switch. The same Unicode host typed directly on the command line is correct. Git for Windows curl 8.22 (an ANSI libidn2 build) behaves like the port; the 8.23.0 target does not.
- **Likely location:** `Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/CurlUrlHost.cs`, `HostAsWindows1252` (around line 52; CGR-059, ADR-0939 cite "Windows curl 8.22.0 build's idn2_lookup_ul"), and `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRedirectLocation.cs` (Latin-1 decoding; `HeaderByteText.Mark`/`Unmark` in `RedirectFollower.Targeted`). curl 8.23.0's WinIDN build treats host bytes as UTF-8.
- **Acceptance check:** on Windows all three repros log `Host: xn--bcher-kva.localhost:P2`, and the `€` variant logs `xn--lzg.localhost`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] on Windows all three repros log `Host: xn--bcher-kva.localhost:P2`, and the `€` variant logs `xn--lzg.localhost`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/FitnessStd334Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 1efcc348 b1581cfc 06ae493a efc6e1b7.
