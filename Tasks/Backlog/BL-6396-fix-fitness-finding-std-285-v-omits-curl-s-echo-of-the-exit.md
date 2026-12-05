---
id: BL-6396
title: Fix fitness finding STD-285: `-v` omits curl's echo of the exit-60 failure text before "closing connection"
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SchannelFailureEcho.cs, Transfer/Networking/Curl.Networking.UnitTests/SchannelFailureEchoVerificationFailuresTests.cs]
requirement: none
created: 2026-12-04
completed:
---
# BL-6396 — Fix fitness finding STD-285: `-v` omits curl's echo of the exit-60 failure text before "closing connection"

## Goal

STD-285 from the outside fitness review of 2026-12-04T2128 no longer reproduces: `-v` omits curl's echo of the exit-60 failure text before "closing connection". Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-285`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (5 cases) · **Area:** `-v` TLS diagnostics, Windows build
- **Repro:** `curl -sv --cacert ca/root_ca.crt https://localhost:39072/x` (a step-ca-revoked certificate behind ghostunnel; the review workspace's `docker/step-ca/README.md` gives the setup, ports 39070–39073). The same for "the revocation status is unknown", `schannel: error 0x00008000` (name constraint), "the certificate or certificate chain is based on an untrusted root" (`--cacert` with the wrong anchor) and "the certificate chain is incomplete".
- **Expected (REF1 8.23.0):** `* schannel: trust for this certificate or one of the certificates in the certificate chain has been revoked` (the failf text), then `* closing connection #0`.
- **Actual (.NET Windows):** only `* closing connection #0`.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/SchannelFailureEcho.cs`, `IsEchoed`: echoes only exit-35 failures and `SchannelUntrustedRoot`, not the `--cacert` verification failures from `ServerCertificateVerification` (revoked, unknown, `error 0x…`, untrusted root, incomplete chain).
- **Acceptance check:** the repro's `-v` output has `* schannel: trust for this certificate or one of the certificates in the certificate chain has been revoked` immediately before `* closing connection #0`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] the repro's `-v` output has `* schannel: trust for this certificate or one of the certificates in the certificate chain has been revoked` immediately before `* closing connection #0`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/SchannelFailureEchoVerificationFailuresTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
