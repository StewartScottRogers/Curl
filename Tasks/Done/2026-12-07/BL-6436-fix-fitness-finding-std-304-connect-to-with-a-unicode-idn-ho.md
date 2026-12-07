---
id: BL-6436
title: Fix fitness finding STD-304: `--connect-to` with a Unicode (IDN) host name never matches, so the transfer goes to the real host
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ConnectToMappings.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd304Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6436 — Fix fitness finding STD-304: `--connect-to` with a Unicode (IDN) host name never matches, so the transfer goes to the real host

## Goal

STD-304 from the outside fitness review of 2026-12-05T1410 no longer reproduces: `--connect-to` with a Unicode (IDN) host name never matches, so the transfer goes to the real host. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-304`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (2 runs, from PowerShell and Git Bash) · **Area:** `--connect-to`, Windows build (Linux not tested) · **Flag:** silent wrong operation (the override is ignored; with a real DNS name the transfer silently reaches the real host)
- **Setup:** a leaf with SAN `xn--bcher-kva.example` under `root.pem`, served by `openssl s_server -www` on `127.0.0.1:20014`.
- **Repro (PowerShell):** `curl-port -sS --ssl-no-revoke --cacert root.pem --connect-to "bücher.example:443:localhost:20014" "https://bücher.example/"`
- **Expected (System32 curl 8.23.0):** the page from the server, exit 0. A punycode entry (`xn--bcher-kva.example:443:localhost:20014`) works in both.
- **Actual:** `curl: (6) Could not resolve host: xn--bcher-kva.example`, exit 6.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/ConnectToMappings.cs`, `Map(host, port)` (about line 125), compares the entry's raw host with the IDN-encoded request host. Encode the entry host the same way.
- **Acceptance check:** the repro prints the server's page and exits 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro prints the server's page and exits 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd304Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: `ConnectToMappings.HostMatches` compared the entry host as written with the URL host, which arrives IDN-encoded (`xn--bcher-kva.example`), so a Unicode entry never matched. Fix: both sides are compared in their punycode form (`IdnForm`, via `CurlUrl.TryParse(...).IdnHost`; a name IDNA cannot convert is compared as written).

Measured: System32 curl 8.23.0 and the rebuilt Curl against a local `openssl s_server -www` (leaf SAN `xn--bcher-kva.example`): the finding's repro prints the page, exit 0, and the punycode entry still works. `--resolve` is NOT affected: curl 8.23.0 itself fails `--resolve "bücher.example:20014:127.0.0.1"` with exit 6 (only the xn-- entry works), and Curl matches that, so no follow-up was filed.

Not verified: Linux or macOS (OpenSSL build). Tests: Networking.UnitTests 5367 passed, Engine.UnitTests 3432 passed.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 5f21b327 e0f1482e 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. --connect-to matches Unicode and punycode host names alike
