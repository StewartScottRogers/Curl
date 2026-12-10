---
id: BL-6640
title: Fix fitness finding STD-410: Windows -v prints schannel: added 1 certificate(s) from CA file for an MD5-signed server certificate refused during the handshake
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltCertificateVerifier.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd410Tests.cs, Transfer/Networking/Curl.Networking.UnitTests/HandBuiltTlsProviderTests.BrokenDigestBeforeCaFile.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6640 â€” Fix fitness finding STD-410: Windows -v prints schannel: added 1 certificate(s) from CA file for an MD5-signed server certificate refused during the handshake

## Goal

STD-410 from the outside fitness review of 2026-12-10T1200 no longer reproduces: Windows -v prints schannel: added 1 certificate(s) from CA file for an MD5-signed server certificate refused during the handshake. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-410`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (`-v` text) · **Confidence:** Confirmed · **Area:** TLS verbose output · **Platforms:** Windows
- **Server:** an MD5-signed leaf under a test intermediate, `openssl s_server … -cipher DEFAULT@SECLEVEL=0`.
- **Repro:** `curl -sv -o NUL --cacert root.pem https://localhost:P/`; also with `--ssl-revoke-best-effort`, `--tls-max 1.2`, `--curves X25519`.
- **Expected** (System32 curl 8.23.0): no "added … from CA file" line (curl fails in InitializeSecurityContext before loading the file).
- **Actual:** the line is printed before the same `SEC_E_INVALID_TOKEN` error. `--ssl-no-revoke` matches.
- **Likely location:** `SchannelVerificationText.Lines` prints the CA line for every failed handshake; skip it when the failure came before certificate verification.
- **Acceptance check:** the repros' `-v` has no "added" line.

The review named no file that exists, so `touches` is empty; set it once the cause is found.

## Acceptance criteria

- [x] the repros' `-v` has no "added" line.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause: the hand-built Schannel-build client reported the --cacert file on every failed handshake whose chain had been presented, but curl refuses a broken-digest (MD5/MD4/MD2) certificate in InitializeSecurityContext, before it loads the file.
- Fix: HandBuiltCertificateVerifier.BrokenDigestSignatureRefused, read by HandBuiltTlsProvider.ReportFailedHandshake to leave out the file and count. Linux/macOS unchanged (the refusal is Schannel-build only).
- Tests: FitnessStd410Tests (verifier flag) and HandBuiltTlsProviderTests.BrokenDigestBeforeCaFile (failed event names no file). Curl.Networking.UnitTests fast: 5748 passed.
- Not verified: live repro against System32 curl; the SslStream route has no broken-digest refusal text path touched.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 74a2cc29 7a2e9792 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. A broken-digest refusal reports no CA file line on the failed handshake
