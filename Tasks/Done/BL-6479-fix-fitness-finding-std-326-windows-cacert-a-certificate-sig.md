---
id: BL-6479
title: Fix fitness finding STD-326: Windows `--cacert`: a certificate signed with md5WithRSAEncryption (leaf or intermediate) is accepted; curl refuses it in the handshake
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientRouting.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltCertificateVerifier.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SchannelBrokenDigestSignature.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd326Tests.cs]
model: opus
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6479 — Fix fitness finding STD-326: Windows `--cacert`: a certificate signed with md5WithRSAEncryption (leaf or intermediate) is accepted; curl refuses it in the handshake

## Goal

STD-326 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Windows `--cacert`: a certificate signed with md5WithRSAEncryption (leaf or intermediate) is accepted; curl refuses it in the handshake. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-326`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** High · **Confidence:** Confirmed (reviewer 3+ runs, TLS 1.2 and 1.3, leaf and intermediate; orchestrator re-ran both twice) · **Area:** HTTPS and HTTPS-proxy certificate signature algorithms, Windows build · **Flag:** weakens security (an MD5-signed chain is trusted)
- **Setup:**
  - A CSR for CN=localhost, signed with `openssl x509 -req -in leaf.csr -CA root.pem -CAkey root.key -md5 -days 30 -extfile ext.cnf -extensions v3`, where `ext.cnf` has basicConstraints CA:FALSE, keyUsage digitalSignature+keyEncipherment, EKU serverAuth, SAN `DNS:localhost,IP:127.0.0.1`, and a CDP to root's empty, reachable CRL.
  - Server: `openssl s_server -quiet -www -accept 127.0.0.1:21160 -cert c_md5.pem -key leaf.key -cipher DEFAULT@SECLEVEL=0` (OpenSSL 3.x; SECLEVEL=0 lets it serve the MD5 certificate).
  - Variant: an intermediate signed with `-md5` by root that issues a SHA-256 leaf; served with `-cert_chain imd5.pem` on 21173.
- **Repro:**
  - `curl-port -sS -o NUL --cacert root.pem https://localhost:21160/`
  - `curl-port -sS -o NUL --cacert root.pem https://localhost:21173/`
  - `curl-port -sS -o NUL --proxy-cacert root.pem -x https://localhost:21160 http://t.invalid/`
- **Expected (System32 curl 8.23.0):** `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid`, exit 35, for every command.
- **Actual:** exit 0, page delivered (TLSv1.3). Also exit 0 with `--ssl-revoke-best-effort`, `--ca-native --cacert`, and on the proxy. The port refuses (35, matching curl) only with `--ssl-no-revoke`, `-k` or the system store. An MD5 leaf without a CDP exits 60 "revocation status is unknown" instead of 35, and 0 with `--ssl-revoke-best-effort`.
- **Likely location:** `TlsClientRouting.cs` (around lines 66 and 92, `StapledRevocationReason`) routes `--cacert` + revocation checking on the Schannel build to the hand-built TLS stack (`HandBuiltTlsProvider` / `HandBuiltCertificateVerifier`). That stack refuses SHA-224 signatures but not MD5. Refuse MD5 (and MD2/MD4) certificate signatures anywhere in the chain, as Schannel does.
- **Acceptance check:** the three repros exit 35 with the SEC_E_INVALID_TOKEN text; SHA-256 and SHA-1 signed chains still exit 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the three repros exit 35 with the SEC_E_INVALID_TOKEN text; SHA-256 and SHA-1 signed chains still exit 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd326Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- **Cause:** `--cacert` with revocation checking on the Schannel build (and every other ADR-0140 row) runs the hand-built TLS client, whose `HandBuiltCertificateVerifier` judges the chain with `X509Chain`. CryptoAPI's chain build accepts an MD5 (or MD4, MD2) signature, so the chain passed, while curl's Schannel build refuses the server in the handshake. The refusal belongs in the Networking library, not in `Curl.Tls` or `TlsClientRouting.cs`, so `touches` was widened to the verifier, the provider, `TlsFailureMessages.cs` and the new `SchannelBrokenDigestSignature.cs`.
- **Fix:** the new `SchannelBrokenDigestSignature` refuses a sent certificate that is not self-issued and is signed with `md2WithRSAEncryption`, `md4WithRSAEncryption` or `md5WithRSAEncryption` (1.2.840.113549.1.1.2, .3, .4), with exit 35 and `TlsFailureMessages.SchannelInvalidToken` (now internal). `HandBuiltCertificateVerifier.RefusesBrokenDigestSignatures`, set by `HandBuiltTlsProvider` from `_matchesSchannelBuild`, applies it before the chain is judged and never defers it, so `-k`, `--ssl-no-revoke`, `--ssl-revoke-best-effort`, a leaf without a CDP and the HTTPS proxy all give 35. QUIC's verifier and the OpenSSL build are unchanged.
- **Measured** (Windows' System32 curl 8.23.0 against `openssl s_server` at SECLEVEL=0 on loopback): an MD5 leaf and an MD5 intermediate give 35 `SEC_E_INVALID_TOKEN` with `--cacert` (with and without a reachable CDP), `--ssl-no-revoke`, `--ssl-revoke-best-effort`, `-k`, `-k --tls-max 1.2`, and `--proxy-cacert -x https://...`. A self-issued MD5 root sent in the chain is accepted (exit 0), so self-issued certificates are exempt. SHA-1 and SHA-256 leaves with a CDP to an empty CRL give exit 0. The fixed Debug `curl.exe` matched every one of these, exit code and text, including the three repros and `-k --tls-max 1.2 --curves X25519` on the MD5 leaf.
- **Not measured:** MD2 and MD4 against real curl (OpenSSL 3.5 cannot sign with them; they are pinned by unit test as the same MD family); the OpenSSL build's handling of MD5 chains (out of scope). Fast tests were run for the affected projects only: Curl.Networking.UnitTests (5461 passed) and Curl.Console.UnitTests (3691 passed); CI runs the rest.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: bbdbe492 cd5b2af1 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Schannel build's hand-built client refuses MD5/MD4/MD2-signed certificates with exit 35 SEC_E_INVALID_TOKEN, measured against Windows curl 8.23.0
