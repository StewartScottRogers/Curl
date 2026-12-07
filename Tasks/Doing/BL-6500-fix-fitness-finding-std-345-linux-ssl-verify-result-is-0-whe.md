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
completed:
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

- [ ] all three repros print `000:1`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Engine/Curl.Engine.UnitTests/FitnessStd345Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 88a99fa4 999c55f3 06ae493a efc6e1b7.
