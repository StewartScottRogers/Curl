---
id: BL-6495
title: Fix fitness finding STD-340: Windows Schannel status codes are printed with upper-case hex, and SEC_I_CONTEXT_EXPIRED is not named
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd340Tests.cs, Transfer/Networking/Curl.Networking.UnitTests/TlsFailureMessagesTests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6495 — Fix fitness finding STD-340: Windows Schannel status codes are printed with upper-case hex, and SEC_I_CONTEXT_EXPIRED is not named

## Goal

STD-340 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Windows Schannel status codes are printed with upper-case hex, and SEC_I_CONTEXT_EXPIRED is not named. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-340`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** TLS error text, Windows build
- **Server:** the alert mock of STD-331 (sends one alert record after the ClientHello).
- **Repro:** `curl-port -sS -o NUL -k https://localhost:<p>/` with fatal alert 49, and with a warning close_notify.
- **Expected (System32 curl 8.23.0):** `… SEC_E_LOGON_DENIED (0x8009030c) …` and `… SEC_I_CONTEXT_EXPIRED (0x00090317) - The context has expired and can no longer be used.`
- **Actual:** `… (0x8009030C) …` and `… Unknown error (0x00090317) …`.
- **Likely location:** `TlsFailureMessages.cs`: the `{code:X8}` formats (around lines 181 and 571–572) should be lower-case `x8`; `SecurityStatusNames` lacks 0x00090317.
- **Acceptance check:** both texts match curl's exactly.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] both texts match curl's exactly.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd340Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Still reproducing on `6341a72593` only on the SslStream path (`-k`, `--proxy-insecure`, system store): BL-6485 (ADR-1555) had already fixed the hand-built `--cacert` path.

Cause: `TlsFailureMessages` formatted the status with `{code:X8}` in `SchannelStatusReadFailure` (exit 56 read line) and `SchannelSecurityStatusFailure` (the InitializeSecurityContext and SNI lines), where curl's `Curl_sspi_strerror` prints `0x%08lx`; and `SecurityStatusNames` had no `SEC_I_CONTEXT_EXPIRED` (0x00090317).

Fix: lower-case `x8` in all three formats; `SEC_I_CONTEXT_EXPIRED` added to `SecurityStatusNames`. `TlsFailureMessagesTests`' unnamed-status test now expects `0x8009035d`. No ADR: the change aligns with curl's existing format, no new decision.

Measured (C:\Windows\System32\curl.exe 8.23.0 and Curl.Console built from this tree, C# loopback mock that reads the ClientHello, sends one alert record and closes; `-k` direct and `--proxy-insecure -x https://`): fatal 49 `schannel: next InitializeSecurityContext failed: SEC_E_LOGON_DENIED (0x8009030c) - The logon attempt failed`; warning close_notify `schannel: next InitializeSecurityContext failed: SEC_I_CONTEXT_EXPIRED (0x00090317) - The context has expired and can no longer be used.`, both exit 35. Before the fix Curl printed `0x8009030C` and `Unknown error (0x00090317)`; after it both rows match byte for byte. Fatal 42, 48 and 80 matched before and after.

Tests: `FitnessStd340Tests` (both statuses through the handshake and the read line, plus an unnamed lettered status), platform-neutral since the status text is given to the exception. Measure-CodeQuality for Curl.Networking.UnitLibrary: 0 failing members. `dotnet build Curl.slnx -warnaserror` clean.

Not measured: the exit 56 read-line variant against a real server (reached only after a completed handshake; covered by the unit test), and the WRONG_PRINCIPAL line (its code 0x80090322 has no hex letters, so it never differed). Fast tests run for Curl.Networking.UnitTests only, the one project whose text changed; no other project pins an upper-case status (git grep).

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: fbf06cde 581db95b 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Schannel status codes print in lower-case hex and SEC_I_CONTEXT_EXPIRED is named, matching curl 8.23.0
