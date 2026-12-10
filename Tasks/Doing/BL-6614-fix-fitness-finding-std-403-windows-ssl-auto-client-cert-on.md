---
id: BL-6614
title: Fix fitness finding STD-403: Windows --ssl-auto-client-cert on the --cacert route presents a personal certificate the server's CA list did not ask for
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd403Tests.cs]
model: opus
requirement: none
created: 2026-12-10
completed:
---
# BL-6614 â€” Fix fitness finding STD-403: Windows --ssl-auto-client-cert on the --cacert route presents a personal certificate the server's CA list did not ask for

## Goal

STD-403 from the outside fitness review of 2026-12-10T1200 no longer reproduces: Windows --ssl-auto-client-cert on the --cacert route presents a personal certificate the server's CA list did not ask for. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-403`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (discloses the user's client certificate, an identity, to any server that requests one) · **Confidence:** Confirmed (2 runs × 3 forms) · **Area:** TLS client certificates · **Platforms:** Windows
- **Setup:** `CurrentUser\MY` holds at least one certificate with a private key, no EKU or clientAuth, **not** issued by the test CA (typical of developer machines).
- **Server:** `openssl s_server -quiet -www -accept 127.0.0.1:P -cert ok.pem -key leaf.key -cert_chain int.pem -verify 1 -CAfile chain.pem` where `chain.pem` holds only the test root and intermediate, so the CertificateRequest names those two CAs. The `-www` page shows `Client certificate` or `no client certificate available`.
- **Repro:**
  - `curl -sS --cacert root.pem --ssl-auto-client-cert https://localhost:P/`
  - `curl -sS --cacert root.pem --curves X25519 --ssl-auto-client-cert https://localhost:P/`
  - `curl -sS -k --curves X25519 --ssl-auto-client-cert https://localhost:P/`
  - `curl -sS --proxy-cacert root.pem --proxy-ssl-auto-client-cert -x https://localhost:P http://t.invalid/` (s_server with `-Verify 1 -CAfile chain.pem`)
- **Expected** (System32 curl 8.23.0): `no client certificate available` for every form (Schannel's automatic credential offers only a certificate whose chain reaches a CA the request names); the proxy form exits 56 `schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE …`.
- **Actual:** the page shows `Client certificate` with the user's unrelated personal certificate, exit 0; the proxy form exits 0. Plain `-k --ssl-auto-client-cert` and `--cacert --ssl-no-revoke --ssl-auto-client-cert` (SslStream route) correctly send nothing. With a server that names no CAs, both send a certificate.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs` (~line 788) calls `ClientCertificateLoader.Load(..., now)`, which uses `AutomaticClientCertificate.Choose` (the first qualifying certificate, picked before the CertificateRequest is seen). The SslStream route already uses `AutomaticClientCertificate.FirstAcceptedBy(certificates, issuers)`. Defer the choice to the CertificateRequest and filter with `IsAcceptedBy` against its `certificate_authorities`.
- **Acceptance check:** all four repros show `no client certificate available` (proxy form exit 56); against an s_server without `-CAfile` both still send a certificate.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] all four repros show `no client certificate available` (proxy form exit 56); against an s_server without `-CAfile` both still send a certificate.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd403Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: ce3616df 5239ecc4 06ae493a efc6e1b7.
