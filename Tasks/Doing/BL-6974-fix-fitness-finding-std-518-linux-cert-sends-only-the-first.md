---
id: BL-6974
title: Fix fitness finding STD-518: Linux: `--cert` sends only the first certificate; the intermediates in the PEM or PKCS#12 file are dropped
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs, Security/Tls/Curl.Tls.UnitLibrary/TlsClientCertificate.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-21
completed:
---
# BL-6974 — Fix fitness finding STD-518: Linux: `--cert` sends only the first certificate; the intermediates in the PEM or PKCS#12 file are dropped

## Goal

Finding STD-518 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-518: Linux: `--cert` sends only the first certificate; the intermediates in the PEM or PKCS#12 file are dropped

- **Certificates:** `root.pem` signs `int.pem`, which signs the leaf for `localhost` and `127.0.0.1`; `leaf.pem` holds the leaf plus the intermediate, unless stated otherwise.
- **Severity:** High. **Confidence:** Confirmed (many cases, two runs). **Area:** client certificates. **Platform:** Linux.
- **Server:** `openssl s_server -accept P -www -cert leaf.pem -key leaf.key -cert_chain int.pem -Verify 5 -verify_return_error -CAfile root.pem`. `cli.pem` holds the client certificate followed by its issuing intermediate `int.pem`.
- **Repro:** `curl -sS --cacert root.pem --cert cli.pem --key cli.key https://localhost:P/`. It also fails with:
  - `--cert cli.p12:secret --cert-type P12`
  - an encrypted key with `--pass`
  - an EC client certificate
  - `--proxy-cert` to an HTTPS proxy
  - `--ssl-reqd imap://`
- **Expected (Linux reference builds):** exit 0; the server logs the chain at depth 2, 1 and 0.
- **Actual:** the server logs only depth 0, with `unable to get local issuer certificate`.
  - TLS 1.3: `curl: (56) OpenSSL SSL_read: OpenSSL/3.5.5: error:0A000418:SSL routines::tlsv1 alert unknown ca, errno 0`, exit 56.
  - TLS 1.2: `curl: (35) TLS connect error: error:0A000418:SSL routines::tlsv1 alert unknown ca`, exit 35.
  - IMAP: exit 56, `response reading failed (errno: 115)`.
  - A client certificate issued directly by the root works.
- **Likely source:** `HandBuiltTlsProvider.ToTlsClientCertificate` (`HandBuiltTlsProvider.cs`, about line 819) builds `new TlsClientCertificate([certificate.RawData], key)`. `ClientCertificateLoader` does not keep the extra certificates.
- **Acceptance check:** the repro exits 0 for the PEM, P12, encrypted-key and `--proxy-cert` forms, over TLS 1.2 and 1.3.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [ ] STD-518's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-21: Created.
- 2026-12-21: Backlog -> Doing. Criteria at claim: 639fd8af be179a8f 06ae493a c271975f efc6e1b7.
