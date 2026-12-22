---
id: BL-7041
title: Fix fitness findings STD-495, STD-549, STD-550: TLS -v lines and the --http1.0 ALPN offer differ from curl
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Output/Curl.Output.UnitLibrary/PeerCertificateText.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltHandshakeMessageTrace.cs, CommandLine/Output/Curl.Output.UnitLibrary/OpenSslTrustText.cs, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapVerboseLines.cs]
requirement: none
created: 2026-12-21
completed:
---
# BL-7041 — Fix fitness findings STD-495, STD-549, STD-550: TLS -v lines and the --http1.0 ALPN offer differ from curl

## Goal

Findings STD-495, STD-549, STD-550 from the outside fitness review of 2026-12-21T1902 no longer reproduce. They are one task because each is a small, Low difference in a related area (Stewart, 2026-12-10: merge the Low findings into clusters).

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. For a finding marked PARTLY FIXED or NOT FIXED, read the Notes of the earlier task that names the same ID (under `Tasks/Done/`) first.

The findings, verbatim:

### STD-495 (PARTLY FIXED): Windows `-v`: the certificate-info block covers every certificate and words the key size differently (rest of STD-495)

- **Certificates:** `root.pem` signs `int.pem`, which signs the leaf for `localhost` and `127.0.0.1`; `leaf.pem` holds the leaf plus the intermediate, unless stated otherwise.
- **Severity:** Low. **Confidence:** Confirmed against Windows' own curl 8.23.0 in about 10 cases (https, IMAP, FTPS, proxy). **Area:** TLS `-v`. **Platform:** Windows.
- **Server:** any TLS server sending a leaf and an intermediate.
- **Repro:** `curl --ssl-no-revoke -v -sS -o NUL --cacert root.pem https://localhost:P/ -w "%{http_code}\n"`
- **Expected:** one block, for the first certificate only, with `*    RSA Public Key (2048 bits)` (`ECC Public Key (256 bits)` for EC).
- **Actual:** a block for each certificate, with `*    RSA Public Key: 2048` or `ECC Public Key: 256`. The `%{certs}` output matches.
- **Related, same writer:** with `--ciphers bogus`, the port omits `* schannel: WARNING: This version of Schannel negotiates a less-secure TLS version than TLS 1.3 because the user set an algorithm cipher list.`
- **Likely source:** `PeerCertificateText.cs`.
- **Acceptance check:** the block equals that of Windows' own curl 8.23.0: one certificate, `(N bits)`.

### STD-549: Linux: remaining TLS `-v` line differences

- **Certificates:** `root.pem` signs `int.pem`, which signs the leaf for `localhost` and `127.0.0.1`; `leaf.pem` holds the leaf plus the intermediate, unless stated otherwise.
- **Severity:** Low. **Confidence:** Confirmed against `curlimages/curl` 8.24.0 (LDAP StartTLS against `byo-curl` 8.24.0). **Area:** TLS `-v`. **Platform:** Linux.
- **Server and repro:** `curl -v -sS -o /dev/null --cacert root.pem <URL>` against `openssl s_server`, an HTTPS proxy, or `curlreview/openldap26:1`.
- **Expected → actual:**
  1. No line after `Connection #0 … left intact` → an extra `} [5 bytes data]`-style line.
  2. After a chain refusal on TLS 1.2, the alert follows `Certificate (11)` → an extra `Server key exchange (12)` pair comes first.
  3. Ed25519 certificate: `Public key type ED25519 (256/128 Bits/secBits)` → `(253/128 …)`.
  4. Second connection to the same server: `* SSL reusing session with ALPN 'http/1.1'`, `* SSL verify result: 0`, and a short handshake → no resumption, full handshake.
  5. TLS through an HTTPS proxy: no second `SSL Trust Anchors:` block → an extra one before the inner Server hello, and shifted `[N bytes data]` lines.
  6. LDAP StartTLS: `* Established connection to …` after the certificate check → missing. On a chain refusal the `SSL certificate problem` line is printed twice.
- **Likely source:** `HandBuiltHandshakeMessageTrace.cs`, `OpenSslTrustText.cs`, `LdapVerboseLines`; for 4, the `SslStream`/hand-built session choice.
- **Acceptance check:** the `-v` output of each case equals `curlimages/curl` 8.24.0's, ignoring ports and byte counts.

### STD-550: `--http1.0` over TLS offers only `http/1.1` in ALPN

- **Severity:** Low. **Confidence:** Confirmed (`curlimages/curl` 8.24.0, `byo-curl` 8.24.0; Windows' own curl 8.23.0). **Area:** ALPN. **Platform:** Windows, Linux.
- **Server:** any TLS server.
- **Repro:** `curl -v -sS -k --http1.0 https://localhost:P/`
- **Expected:** `* ALPN: curl offers http/1.0,http/1.1`
- **Actual:** `* ALPN: curl offers http/1.1`
- **Likely source:** the ALPN list built for the TLS providers; I found no `http/1.0` string in `Transfer`, `Security` or `Original`.
- **Acceptance check:** the repro prints the expected line and the ClientHello carries both names.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [ ] STD-495's acceptance check holds on the platforms it names.
- [ ] STD-549's acceptance check holds on the platforms it names.
- [ ] STD-550's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-21: Created.
