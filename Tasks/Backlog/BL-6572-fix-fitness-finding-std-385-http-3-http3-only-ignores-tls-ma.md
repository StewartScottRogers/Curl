---
id: BL-6572
title: Fix fitness finding STD-385: HTTP/3 (--http3-only) ignores --tls-max and --curves
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd385Tests.cs]
requirement: none
created: 2026-12-09
completed:
---
# BL-6572 — Fix fitness finding STD-385: HTTP/3 (--http3-only) ignores --tls-max and --curves

## Goal

STD-385 from the outside fitness review of 2026-12-08T2149 no longer reproduces: HTTP/3 (--http3-only) ignores --tls-max and --curves. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-385`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (a TLS restriction the user asked for is silently ignored) · **Confidence:** Confirmed (Windows 2–3 runs, Linux 1; confirmed in the source) · **Area:** HTTP/3 / QUIC TLS options
- **Server:** the aioquic 1.9.3 HTTP/3 mock with a self-signed P-256 certificate (aioquic does not offer secp521r1).
- **Repro:**
  - `curl -sSk --http3-only -m 10 --tls-max 1.2 https://127.0.0.1:<p>/ -o NUL -w "[%{exitcode}]\n"`
  - The same with `--tls-max 1.1`.
  - The same with `--curves secp521r1`.
- **Expected (curl 8.23.0, byo-curl):** `--tls-max 1.2` and `1.1`: `curl: (35) Failed to connect to <host>:<p> after N ms: SSL connect error` (QUIC needs TLS 1.3). `--curves secp521r1`: `curl: (7) Failed to connect to <host>:<p> after N ms: Could not connect to server`. `--curves secp384r1` succeeds on both.
- **Actual (.NET, Windows and Linux):** exit 0 and the body for all three; `-v` shows `TLSv1.3 / TLS_AES_256_GCM_SHA384`. With `--http3` (fallback allowed) and `--tls-max 1.2` both clients use TCP and exit 0, so only `--http3-only` differs.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs`, `PrepareTls`: it applies only `--ciphers`/`--tls13-ciphers` (`SelectCipherSuites`) and the client certificate; `SupportedGroups`/`KeyShareGroups` always come from `QuicClientSettings.CreateOpenSslTlsSettings`/`CreateLibreSslTlsSettings`, and a `--tls-max` below 1.3 is never checked.
- **Acceptance check:** on both builds `--http3-only --tls-max 1.2` exits 35, `--http3-only --curves secp521r1` against aioquic exits 7, and `--curves secp384r1` still exits 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] on both builds `--http3-only --tls-max 1.2` exits 35, `--http3-only --curves secp521r1` against aioquic exits 7, and `--curves secp384r1` still exits 0.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd385Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-09: Created.
