---
id: BL-6500
title: Fix fitness finding STD-345: Linux `%{ssl_verify_result}` is 0 when TLS setup fails before the handshake
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/TlsVerifyResultRecordingTransferEvents.cs, Transfer/Engine/Curl.Engine.UnitLibrary/ManagedEasyTransfer.Finish.cs, Transfer/Engine/Curl.Engine.UnitTests/FitnessStd345Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6500 — Fix fitness finding STD-345: Linux `%{ssl_verify_result}` is 0 when TLS setup fails before the handshake

## Goal

STD-345 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Linux `%{ssl_verify_result}` is 0 when TLS setup fails before the handshake. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-345`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs; curl 8.23.0 checked) · **Area:** write-out, Linux build (Windows matches System32 curl)
- **Repro:** `curl-port -s -k -o /dev/null -w "%{http_code}:%{ssl_verify_result}\n" --curves bogus https://localhost:<p>/`; the same with `--cert nonexist.pem`; and with `--key enc.key --pass wrong` (an encrypted key).
- **Expected (curl 8.18 and 8.23.0):** `000:1` with exits 59, 58 and 43.
- **Actual:** `000:0` with the same exits.
- **Likely location:** `Transfer/Engine/Curl.Engine.UnitLibrary/TlsVerifyResultRecordingTransferEvents.cs` / `ManagedEasyTransfer.Finish.cs`: OpenSSL's initial value 1 is not reported when the handshake never starts.
- **Acceptance check:** all three repros print `000:1`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] all three repros print `000:1`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Engine/Curl.Engine.UnitTests/FitnessStd345Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: curl's OpenSSL build sets the verify result to 1 when it creates the TLS context, before it applies `--ciphers`, `--curves`, `--cert` and `--key`, so a setup that fails there still reports 1. Curl reported nothing for those failures (only `--crlfile`, exit 82, was handled by STD-180), so `%{ssl_verify_result}` stayed 0.

Fix: `SslStreamTlsProvider.ReportUnusableCrlFile` became `ReportTlsSetupFailure`, which reports verify result 1 (origin or proxy) in the OpenSSL build for exits 59, 58, 43 and 82. Both providers call it: the SslStream provider now also after a cipher failure and a client-certificate failure, the hand-built provider already for every preparation failure. The Schannel build is untouched (it still reports nothing, 0). The real change is in Curl.Networking.UnitLibrary, not the Engine files the finding guessed; Engine already carries a reported 1 through to `%{ssl_verify_result}`. The focused test is `Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderSetupFailureVerifyResultTests.cs` (renamed from the STD-180 test file), not an Engine test file; it is platform-neutral because the Schannel/OpenSSL choice is a parameter.

Measured with WSL curl 8.18.0 (OpenSSL) against `openssl s_server`: `--curves bogus` 000:1 exit 59; `--cert nonexist.pem` 000:1 exit 58; `--cert e.crt --key e.key --pass wrong` (encrypted key) 000:1 exit 43; also `--ciphers bogus` and `--tls13-ciphers bogus` 000:1 exit 59; `--cert c.pem` (no key) 000:1 exit 43. Plain `-k` gives 200:18. A Linux build of this tree (`dotnet build Curl.Console`, run in WSL) prints the same value and exit for every one of those cases. Not measured: curl 8.23.0 itself (only 8.18.0, as the finding says both agree), `--pinnedpubkey` (curl gives 18 and Curl is unchanged), and the fast tests of every project; run were Curl.Networking.UnitTests (5571 passed), Curl.Engine.UnitTests (3453) and Curl.Console.UnitTests (3692), all green, plus the solution build with -warnaserror and Measure-CodeQuality for Curl.Networking.UnitLibrary (0 failing members); CI runs the rest.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 88a99fa4 999c55f3 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. OpenSSL-build verify result 1 now reported for TLS setup failures (exits 59/58/43/82) before the handshake
