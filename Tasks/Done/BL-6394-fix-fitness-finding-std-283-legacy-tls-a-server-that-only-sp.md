---
id: BL-6394
title: Fix fitness finding STD-283: legacy TLS: a server that only speaks a lower TLS version answers with a protocol_version alert, and the port prints a different exit-35 text
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitTests/SchannelAlgorithmMismatchMappingTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6394 — Fix fitness finding STD-283: legacy TLS: a server that only speaks a lower TLS version answers with a protocol_version alert, and the port prints a different exit-35 text

## Goal

STD-283 from the outside fitness review of 2026-12-04T2128 no longer reproduces: legacy TLS: a server that only speaks a lower TLS version answers with a protocol_version alert, and the port prints a different exit-35 text. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-283`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** TLS version negotiation errors, Windows build
- **Server:** `curlreview/openssl-tls:1` from the review workspace's `docker/openssl-tls` (README has the full run command): `docker run -d --name r1-ossl -e OCSP_URL=http://127.0.0.1:39115 -p 127.0.0.1:39110:4410 … curlreview/openssl-tls:1`; port 39110 is TLS 1.0 only. CA: `docker cp r1-ossl:/pki/ca.crt ossl-ca.crt`.
- **Repro:** `curl -sS --cacert ossl-ca.crt --tlsv1.1 --tls-max 1.1 https://localhost:39110/hello.txt` and `curl -sS --cacert ossl-ca.crt --tlsv1.1 --tls-max 1.2 https://localhost:39110/hello.txt`
- **Expected (REF1 8.23.0), both:** `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_ALGORITHM_MISMATCH (0x80090331) - The client and server cannot communicate, because they do not possess a common algorithm.`, exit 35.
- **Actual (.NET Windows), exit 35:** first: `curl: (35) schannel: failed to receive handshake, SSL/TLS connection failed`; second: `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs …`. All other TLS 1.0/1.1/1.2 combinations on ports 39110–39112 match.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs`, `SchannelSslConnectError`: the `offersOnlyVersionsBelowTls12` branch and the SEC_E_ILLEGAL_MESSAGE mapping apply where Schannel reports SEC_E_ALGORITHM_MISMATCH (server alert 70, protocol_version).
- **Acceptance check:** both repros print the SEC_E_ALGORITHM_MISMATCH line above and exit 35.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] both repros print the SEC_E_ALGORITHM_MISMATCH line above and exit 35.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/SchannelAlgorithmMismatchMappingTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: a8c0d5fe 36cc4236 06ae493a efc6e1b7.
- 2026-12-05: Measured on this machine against openssl s_server -tls1 (TLS 1.0 only) with curl 8.23.0: `--tlsv1.1 --tls-max 1.1` and `--tlsv1.1 --tls-max 1.2` both print `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_ALGORITHM_MISMATCH (0x80090331) - The client and server cannot communicate, because they do not possess a common algorithm.` Before the fix Curl printed `failed to receive handshake` and `SEC_E_ILLEGAL_MESSAGE`; after it, Curl prints the reference line for both, exit 35. Cause: the server answers a ServerHello below the client minimum (no alert), which Schannel reports locally as ALGORITHM_MISMATCH; Tls12ClientHandshake now flags it (TlsHandshakeFailure.ServerChoseVersionBelowMinimum) and TlsFailureMessages maps it. Against a TLS 1.2-only server the existing lines are unchanged (UNSUPPORTED_FUNCTION / ILLEGAL_MESSAGE, re-measured equal).
- 2026-12-05: Doing -> Done. Fixed; tests pass
