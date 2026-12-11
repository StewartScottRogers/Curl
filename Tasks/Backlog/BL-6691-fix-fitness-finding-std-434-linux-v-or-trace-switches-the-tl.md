---
id: BL-6691
title: Fix fitness finding STD-434: Linux: -v or --trace switches the TLS code path, so a cipher list OpenSSL refuses locally is sent to the server and the error and %{ssl_verify_result} change
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.TlsHandshake.cs]
requirement: none
created: 2026-12-10
completed:
---
# BL-6691 â€” Fix fitness finding STD-434: Linux: -v or --trace switches the TLS code path, so a cipher list OpenSSL refuses locally is sent to the server and the error and %{ssl_verify_result} change

## Goal

STD-434 from the outside fitness review of 2026-12-10T2143 no longer reproduces: Linux: -v or --trace switches the TLS code path, so a cipher list OpenSSL refuses locally is sent to the server and the error and %{ssl_verify_result} change. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (against OpenSSL 4.1.1 and 3.5.5 servers) · **Area:** TLS, `--tls13-ciphers` / `--ciphers` · **Platform:** Linux
- **Server:** `openssl s_server -accept 22501 -www -quiet -cert leaf.pem -key leaf.key` (leaf for `localhost`, CA `ca.pem`).
- **Repro:**
  1. `curl -sS -o /dev/null -w 'vr=%{ssl_verify_result}\n' --cacert ca.pem --tlsv1.3 --tls13-ciphers TLS_AES_128_CCM_8_SHA256 https://localhost:22501/`
  2. The same with `-v` added, or with `--trace-ascii /dev/null`.
  3. `--tls-max 1.2 --ciphers ECDHE-ECDSA-AES128-GCM-SHA256` against the RSA server, with and without `-v`.
- **Expected (curl 8.18 and 8.23.0, with and without `-v`):** no ClientHello is sent; `-v` shows `* TLSv1.3 (OUT), TLS alert, internal error (592):`; `curl: (35) TLS connect error: error:0A0000B5:SSL routines::no ciphers available`; `vr=1`. Case 3: `vr=1` both ways.
- **Actual:** without `-v` the port matches. With `-v` or `--trace-ascii` it prints `* TLSv1.3 (OUT), TLS handshake, Client hello (1):`, sends the ClientHello, receives `* TLSv1.3 (IN), TLS alert, handshake failure (552):` and ends with `curl: (35) TLS connect error: error:0A000410:SSL routines::ssl/tls alert handshake failure` and `vr=0`. Case 3: `vr=1` without `-v`, `vr=0` with `-v`. Turning on tracing changes what the transfer does, so `-v` no longer shows what a normal run does.
- **Likely location:** the TLS provider choice in `Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.TlsHandshake.cs` and `HandBuiltTlsProvider*`: the provider used when tracing does not apply OpenSSL's local cipher and security-level checks, and records no verify result of 1 for a handshake that fails before verification.
- **Acceptance check:** commands 1 and 2 both exit 35 with `no ciphers available` and `vr=1`; the `-v` run shows no `Client hello` line. Case 3 prints `vr=1` with and without `-v`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] The finding's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-10: Created.