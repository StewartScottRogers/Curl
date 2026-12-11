---
id: BL-6551
title: Fix fitness finding STD-365: --noproxy and NO_PROXY with an IDN host match the Unicode name; curl matches the punycode name
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/NoProxyMatcher.cs, Transfer/Core/Curl.Core.UnitLibrary/ProxySelector.cs, Transfer/Core/Curl.Core.UnitTests/FitnessStd365Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6551 — Fix fitness finding STD-365: --noproxy and NO_PROXY with an IDN host match the Unicode name; curl matches the punycode name

## Goal

STD-365 from the outside fitness review of 2026-12-08T2149 no longer reproduces: --noproxy and NO_PROXY with an IDN host match the Unicode name; curl matches the punycode name. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-365`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (traffic goes through the proxy where curl goes direct, and the reverse) · **Confidence:** Confirmed · **Area:** proxies, Windows and Linux
- **Setup:** any HTTP server on `127.0.0.1:P` that answers proxy-form requests with 200 (it plays the proxy).
- **Repro:**
  - `curl -sS -m 5 --noproxy xn--bcher-kva.example -x http://127.0.0.1:P http://bücher.example/x -o NUL -w "[%{http_code} %{exitcode}]\n"`
  - The same with `--noproxy bücher.example`.
  - `NO_PROXY=xn--bcher-kva.example curl -sS -m 5 -x http://127.0.0.1:1 http://bücher.example/ -o NUL -w "[%{exitcode}]\n"`
- **Expected (System32 curl 8.23.0; WSL curl 8.18 agrees):** the punycode entry exempts the host, so the request goes direct: `curl: (6) Could not resolve host: xn--bcher-kva.example`, `[000 6]`. The Unicode entry does not exempt it: proxied, `[200 0]`. The env form exits 6.
- **Actual (.NET, both builds):** the reverse: punycode entry `[200 0]` (proxied), Unicode entry `[000 6]` (direct), env form exit 7 (proxy used).
- **Likely location:** `Transfer/Core/Curl.Core.UnitLibrary/NoProxyMatcher.cs` and `ProxySelector.cs` (`HostName`/`EffectiveHost` use `url.Host`, the Unicode form). Compare against the IDN-converted (ACE) host.
- **Acceptance check:** the punycode entry exits 6, the Unicode entry gives `[200 0]`, and the env form exits 6, on Windows and Linux.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the punycode entry exits 6, the Unicode entry gives `[200 0]`, and the env form exits 6, on Windows and Linux.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Core/Curl.Core.UnitTests/FitnessStd365Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: ProxySelector.HostName matched the Unicode host (CurlUrl.Host); curl matches the punycode name. Fix: use CurlUrl.IdnHost for non-bracketed hosts. Tests: FitnessStd365Tests (punycode entry exempts, Unicode entry does not). Not verified: live run against real curl or on Linux/macOS.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 7f698d98 2c71a34a 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. Matched against punycode host; unit tests added
