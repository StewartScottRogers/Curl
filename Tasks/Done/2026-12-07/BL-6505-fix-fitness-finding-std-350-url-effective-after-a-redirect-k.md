---
id: BL-6505
title: Fix fitness finding STD-350: `%{url_effective}` after a redirect keeps percent-encoding in the host
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRedirectLocation.cs, Transfer/Core/Curl.Core.UnitTests/FitnessStd350Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6505 — Fix fitness finding STD-350: `%{url_effective}` after a redirect keeps percent-encoding in the host

## Goal

STD-350 from the outside fitness review of 2026-12-07T0124 no longer reproduces: `%{url_effective}` after a redirect keeps percent-encoding in the host. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-350`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs, Linux 1, byo-curl) · **Area:** write-out, both builds
- **Repro:** a mock 302 with `Location: http://local%68ost:<P2>/pct`, then `curl-port -sS -L -o NUL -w "%{url_effective}\n" http://127.0.0.1:<P1>/`
- **Expected (System32 curl 8.23.0, byo-curl 8.23.0):** `http://localhost:<P2>/pct` (for `b%C3%BCcher`, `http://bücher.localhost:<P2>/…`).
- **Actual:** `http://local%68ost:<P2>/pct`. The request itself goes to the right host; a percent-encoded host typed on the command line is already decoded in the write-out.
- **Likely location:** `RedirectFollower.AsEffectiveUrl` / `HttpRedirectLocation.NormalizeAbsolute`: decode the host when building the effective URL.
- **Acceptance check:** the repro prints `http://localhost:<P2>/pct`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro prints `http://localhost:<P2>/pct`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Core/Curl.Core.UnitTests/FitnessStd350Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: `RedirectFollower.AsEffectiveUrl` (the effective URL after a followed hop) kept the target's host as the `Location` wrote it, so `local%68ost` stayed escaped. The request itself already went to the decoded host.

Measured (System32 curl 8.23.0, PowerShell loopback 302 server): `Location: http://local%68ost:P/pct` prints `http://localhost:P/pct`; `b%C3%BCcher.localhost` prints `http://bücher.localhost:P/x`; `LOCAL%68ost` prints `LOCALhost` (case kept) and escapes in the path and query (`/a%20b?q=%41`) stay as written.

Fix: new `RedirectFollower.HostPercentDecoded` decodes the `%XX` escapes of the host only (not user info, port, path or query) when the effective URL is built; bytes are UTF-8 text, or one byte per character when the target held header bytes. A bracketed IPv6 host (zone id `%25`) and malformed escapes are left alone. The built Curl.Console now prints the expected text for both cases against the same server.

Tests: `FitnessStd350Tests` (three follow-through cases and a data-driven `HostPercentDecoded` table). Curl.Core fast tests 2125 passed, 0 failed; `dotnet build Curl.slnx -warnaserror` clean.

Not measured: Linux curl (WSL) and the header-byte (raw high byte plus escape) combination against real curl; the latter is only unit tested. `HttpRedirectLocation.NormalizeAbsolute` needed no change.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: ac485f33 0c3b35da 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. url_effective after a redirect now decodes the percent escapes of the host, as curl 8.23.0 does
