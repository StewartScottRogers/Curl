---
id: BL-6478
title: Fix fitness finding STD-325: Windows `--cacert`: a forged OCSP staple, signed by a look-alike issuer certificate the server sends, clears an unknown revocation status
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/OcspStapleVerifier.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs, Security/Tls/Curl.Tls.UnitTests/FitnessStd325Tests.cs]
model: opus
requirement: none
created: 2026-12-07
completed:
---
# BL-6478 — Fix fitness finding STD-325: Windows `--cacert`: a forged OCSP staple, signed by a look-alike issuer certificate the server sends, clears an unknown revocation status

## Goal

STD-325 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Windows `--cacert`: a forged OCSP staple, signed by a look-alike issuer certificate the server sends, clears an unknown revocation status. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-325`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** High · **Confidence:** Confirmed (reviewer 4+ runs direct, and through an HTTPS proxy, a plain CONNECT proxy, an HSTS upgrade and with `--cert-status`; orchestrator re-ran it twice direct, twice with an intermediate anchor, and through the HTTPS proxy) · **Area:** HTTPS and HTTPS-proxy revocation, Windows build, `--cacert`/`--proxy-cacert` with default revocation checking · **Flag:** weakens security (revocation bypass by a server that controls only its own chain)
- **PKI (any tool; the review used Python `cryptography` and the openssl CLI):**
  - `root.pem`: self-signed root. Its empty CRL is served over HTTP (any reachable URL).
  - `intOK.pem`: intermediate CA issued by root, with a CDP pointing at root's reachable CRL; it also has an empty CRL of its own.
  - Leaf `ld.pem`: issued by intOK, SAN `localhost` and `127.0.0.1`, CDP `http://127.0.0.1:21999/dead.crl` (nothing listens there, so its revocation status is unknown).
  - `fakeint.pem`: a **self-signed** CA certificate with exactly intOK's subject DN but a new key.
  - `ld_forged.der`: a "good" OCSP response for ld. Its CertID hashes fakeint's name and key (SHA-1), its responder ID is fakeint's key hash, and fakeint's key signs it.
  - Variant: leaf `lnone.pem` under intOK with no CDP and no AIA, and a forged staple `lnone_forged.der` built the same way.
- **Servers:**
  - `openssl s_server -quiet -www -accept 127.0.0.1:21006 -cert ld.pem -key ld.key -cert_chain fake_then_real.pem -status_file ld_forged.der`, where `fake_then_real.pem` is fakeint.pem followed by intOK.pem.
  - `openssl s_server -quiet -www -accept 127.0.0.1:21026 -cert lnone.pem -key lnone.key -cert_chain fakeint.pem -status_file lnone_forged.der`
- **Repro:**
  - `curl-port -sS -o NUL --cacert root.pem https://localhost:21006/`
  - `curl-port -sS -o NUL --cacert intOK.pem https://localhost:21026/`
  - `curl-port -sS -o NUL --proxy-cacert root.pem -x https://localhost:21006 http://target.invalid/`
- **Expected (`C:\Windows\System32\curl.exe` 8.23.0):** `curl: (60) schannel: the revocation status is unknown`, exit 60, for all three commands.
- **Actual:** exit 0, empty stderr, page delivered, in all three forms. Also exit 0 with `--cert-status`, through a plain CONNECT proxy, and on an HSTS upgrade of `http://localhost:21006/`. Controls: the same leaf with a genuine staple signed by intOK exits 0 on both curls; with no staple both exit 60; a leaf listed on a reachable CRL is still refused. Only the forged staple is wrong.
- **Likely location:** `Security/Tls/Curl.Tls.UnitLibrary/OcspStapleVerifier.cs`, `FindIssuer`: it takes the first certificate whose subject equals the leaf's issuer name. It is fed by `ServerCertificateVerification.IssuerCandidates` (`Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs`), which puts the server-sent certificates first. Judge the staple against the issuer element of the built and verified chain (`chain.ChainElements[1]`, or the anchor), never against a server-sent certificate matched by name. Check the same verifier on ftps, imaps, pop3s, smtps and ldaps.
- **Acceptance check:** all three repros exit 60 with `curl: (60) schannel: the revocation status is unknown`; the same leaf with a staple signed by the real intOK still exits 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] all three repros exit 60 with `curl: (60) schannel: the revocation status is unknown`; the same leaf with a staple signed by the real intOK still exits 0.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Security/Tls/Curl.Tls.UnitTests/FitnessStd325Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: fdee708d b2a92c75 06ae493a efc6e1b7.
