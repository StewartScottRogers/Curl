---
id: BL-6632
title: Fix fitness finding STD-400: Linux %{ssl_verify_result} is 0 when the CA file cannot be loaded or the handshake fails before verification; curl reports 1
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/TlsVerifyResultRecordingTransferEvents.cs, Transfer/Engine/Curl.Engine.UnitLibrary/EngineTransferState.cs, Transfer/Engine/Curl.Engine.UnitTests/FitnessStd400Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6632 â€” Fix fitness finding STD-400: Linux %{ssl_verify_result} is 0 when the CA file cannot be loaded or the handshake fails before verification; curl reports 1

## Goal

STD-400 from the outside fitness review of 2026-12-10T1200 no longer reproduces: Linux %{ssl_verify_result} is 0 when the CA file cannot be loaded or the handshake fails before verification; curl reports 1. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-400`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** TLS write-out · **Platforms:** Linux
- **Server:** `openssl s_server -accept <p> -www -cert leaf.pem -key leaf.key` (RSA leaf for localhost signed by `ca.pem`).
- **Repro:** `curl -sS -m5 -o /dev/null -w "%{ssl_verify_result}\n" <opts> https://localhost:<p>/` with `<opts>` one of:
  - (a) `--cacert junk.pem` (also an empty file, a DER file, a directory, `CURL_CA_BUNDLE=nope.pem`, `SSL_CERT_FILE=nope.pem`), exit 77;
  - (b) `--cacert ca.pem --sigalgs ecdsa_secp256r1_sha256` against the RSA certificate, exit 35;
  - (c) `--cacert ca.pem --cert-status` against `s_server -status_file /dev/null`, exit 35.
- **Expected** (curl 8.18 and 8.23.0): `1` in every case. **Actual:** `0` in (a), (b), (c); exit codes and stderr match. A `--ciphers` mismatch already gives `1`.
- A script reading `ssl_verify_result=0` concludes the certificate was verified.
- **Likely location:** `Transfer/Engine/Curl.Engine.UnitLibrary/TlsVerifyResultRecordingTransferEvents.cs` / `EngineTransferState.cs`: start the value at 1 when the TLS connect starts and change it only when verification has actually run.
- **Acceptance check:** (a), (b), (c) print `1`; a verified connection prints `0`; `-k` against a bad certificate still prints the OpenSSL code.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] (a), (b), (c) print `1`; a verified connection prints `0`; `-k` against a bad certificate still prints the OpenSSL code.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Engine/Curl.Engine.UnitTests/FitnessStd400Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: the OpenSSL build's verify result starts at 1; this provider reported nothing (so 0) when the --cacert file could not be loaded (exit 77, ReportTlsSetupFailure lacked SslCacertBadfile) or when the handshake failed before the validation callback ran (--sigalgs, --cert-status; JudgeFailedHandshake kept the Unobserved result). Fix: both now report 1 in the OpenSSL build (SslStreamTlsProvider.cs); Schannel (Windows) keeps reporting nothing (0). A verified connection and -k against a bad certificate are untouched. Test: Transfer/Networking/Curl.Networking.UnitTests/FitnessStd400Tests.cs (the fix is in Networking, not Engine) plus a SslCacertBadfile row in SslStreamTlsProviderSetupFailureVerifyResultTests.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 232265c4 452a5743 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. OpenSSL build reports verify result 1 for unloadable CA file and pre-verification handshake failures
