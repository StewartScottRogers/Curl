---
id: BL-6549
title: Fix fitness finding STD-363: Windows: an MD5-signed certificate whose subject equals its issuer's name is accepted (gap in the STD-326 fix)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SchannelBrokenDigestSignature.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd363Tests.cs]
model: opus
requirement: none
created: 2026-12-09
completed:
---
# BL-6549 — Fix fitness finding STD-363: Windows: an MD5-signed certificate whose subject equals its issuer's name is accepted (gap in the STD-326 fix)

## Goal

STD-363 from the outside fitness review of 2026-12-08T2149 no longer reproduces: Windows: an MD5-signed certificate whose subject equals its issuer's name is accepted (gap in the STD-326 fix). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-363`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium (weakens security) · **Confidence:** Confirmed · **Area:** TLS, Windows build: HTTPS, HTTPS proxy, imaps/ftps/smtps/pop3s/ldaps
- **Setup (OpenSSL 3.x):**
  - `root.pem`: a self-signed RSA root. `intOK.pem` (subject `CN=R1 Int OK, O=R1 Review`): an intermediate issued by the root, with an empty CRL served over HTTP.
  - A server certificate whose subject is the intermediate's own name, signed with MD5:
    - `openssl req -new -key leaf.key -subj "/CN=R1 Int OK/O=R1 Review" -out selfname.csr`
    - `openssl x509 -req -in selfname.csr -CA intOK.pem -CAkey intOK.key -md5 -days 30 -extfile ext.cnf -extensions v3 -out md5selfname.pem`
    - `ext.cnf` section `[v3]`: `basicConstraints=critical,CA:FALSE`, `keyUsage=critical,digitalSignature,keyEncipherment`, `extendedKeyUsage=serverAuth`, `subjectAltName=DNS:localhost,IP:127.0.0.1`, `crlDistributionPoints=URI:<the intermediate's empty CRL>`.
  - Server: `openssl s_server -quiet -www -accept 127.0.0.1:41220 -cipher DEFAULT@SECLEVEL=0 -cert md5selfname.pem -key leaf.key -cert_chain intOK.pem`
- **Repro (in the PKI folder):**
  - `curl -sS -o NUL --cacert root.pem https://localhost:41220/`
  - `curl -sS -o NUL --proxy-cacert root.pem -x https://localhost:41220 http://t.invalid/`
  - `curl -sS -o NUL -k --curves X25519 https://localhost:41220/`
  - `curl -sS -o NUL --cacert root.pem --ssl-no-revoke --curves X25519 https://localhost:41220/`
  - `curl -sS -o NUL --cacert root.pem --ssl-revoke-best-effort https://localhost:41220/`
  - `curl -sS -o NUL -m 5 --cacert root.pem imaps://localhost:41220/` (and the same with ftps, smtps, pop3s, ldaps)
- **Expected (System32 curl 8.23.0):** every command exits 35 with `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid`.
- **Actual (.NET):** the https and proxy forms exit 0 and deliver the page. imaps, ftps, smtps and pop3s complete the TLS handshake and then time out (exit 28); ldaps exits 38 `bind via ldap_win_bind Server Down`. Only the SslStream route (`-k` alone, or `--cacert --ssl-no-revoke` without `--curves`) refuses with exit 35.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/SchannelBrokenDigestSignature.cs`, `IsRefused`: it exempts any certificate whose SubjectName bytes equal its IssuerName bytes as a "self-signed root". A non-root certificate can carry its issuer's name. Exempt a certificate only when it is truly self-signed (its own key verifies its signature), or only the trust anchor. An intermediate named like its root probably passes the same way (not tested).
- **Acceptance check:** every repro above exits 35 with the SEC_E_INVALID_TOKEN line; a genuinely self-signed MD5 root sent in the chain (`-cert_chain` = intOK.pem plus an MD5 self-signed copy of root.pem) still exits 0, as on curl.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] every repro above exits 35 with the SEC_E_INVALID_TOKEN line; a genuinely self-signed MD5 root sent in the chain (`-cert_chain` = intOK.pem plus an MD5 self-signed copy of root.pem) still exits 0, as on curl.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd363Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-09: Created.
