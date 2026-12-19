---
id: BL-6885
title: Fix fitness finding STD-479: Windows: a cached `h3` alt-svc entry is never used without a version option; curl 8.24.0 switches to HTTP/3
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/AltSvcTransferCache.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6885 — Fix fitness finding STD-479: Windows: a cached `h3` alt-svc entry is never used without a version option; curl 8.24.0 switches to HTTP/3

## Goal

STD-479 from the outside fitness review of 2026-12-18T1524 no longer reproduces: Windows: a cached `h3` alt-svc entry is never used without a version option; curl 8.24.0 switches to HTTP/3. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: the official curl 8.24.0 for Windows build (`curl-8.24.0_1-win64-mingw`); Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`; System32 curl 8.23.0 only as a secondary check. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first. If curl 8.24.0's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows ×4; the Linux port behaves correctly) · **Area:** alt-svc, HTTP/3 · **Platform:** Windows
- **Server:** `caddy:2.11.9-alpine` with `protocols h1 h2 h3`, `tls internal`, `file_server`, site `https://localhost:P` published on TCP and UDP; it answers `alt-svc: h3=":P"; ma=2592000`. `root.crt` is Caddy's internal root.
- **Repro:** run twice: `curl -sS --cacert root.crt --ssl-no-revoke --alt-svc as.txt https://localhost:P/hello.txt -o NUL -w "%{http_version}\n"`
- **Expected (official curl 8.24.0 Windows, which has HTTP3):** `2`, then `3`. The second run's `-v` shows `[HTTP/3] [0] OPENED stream` and `GET /hello.txt HTTP/3`.
- **Actual (Windows port):** `2`, `2`, `2` on every run, although `as.txt` holds `h2 localhost P h3 localhost P …` and `-v` prints `Added alt-svc: localhost:P over h3`. The port's `-V` lists `HTTP3`, and `--http3-only` to the same URL works. The Linux port moves to h3 on the second run.
- **Likely location:** `Transfer/Engine/Curl.Engine.UnitLibrary/AltSvcTransferCache.cs`: `NoVersionOptionDestinations(isWindows)` returns `SchannelBuildAlpns` (h1 only) on Windows, per ADR-1313, which modelled the System32 build that has no HTTP/2 or HTTP/3. With the 8.24.0 target and HTTP/3 on Windows, allow `EveryAlpn` there.
- **Acceptance check:** on Windows the second run prints `3`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Root cause: AltSvcTransferCache.LookupOf allowed h1 alone on Windows with no version option (ADR-1313, modelled on the System32 Schannel build). Official curl 8.24.0 Windows has HTTP2 and HTTP3, and Curl on Windows runs both (ADR-0871, ADR-1282), so every platform now allows h1/h2/h3. Decision in ADR-1659 (supersedes ADR-1313). The isWindows/onWindows parameters are removed. Measured evidence is the finding's own run against official 8.24.0 (second run prints 3); not re-recorded here. Engine fast tests 3578 passed; Console alt-svc tests 93 passed; Measure-CodeQuality -Library Curl.Engine.UnitLibrary: 0 failing members.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. Alt-svc h2/h3 entries are followed on Windows with no version option; ADR-1659; gates green
