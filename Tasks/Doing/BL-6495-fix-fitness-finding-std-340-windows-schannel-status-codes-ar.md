---
id: BL-6495
title: Fix fitness finding STD-340: Windows Schannel status codes are printed with upper-case hex, and SEC_I_CONTEXT_EXPIRED is not named
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd340Tests.cs]
requirement: none
created: 2026-12-07
completed:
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

- [ ] both texts match curl's exactly.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd340Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: fbf06cde 581db95b 06ae493a efc6e1b7.
