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
completed: 2026-12-07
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

- [x] all three repros exit 60 with `curl: (60) schannel: the revocation status is unknown`; the same leaf with a staple signed by the real intOK still exits 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Security/Tls/Curl.Tls.UnitTests/FitnessStd325Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- Cause: `OcspStapleVerifier.FindIssuer` took the first certificate whose subject equalled the leaf's issuer name. `ServerCertificateVerification.IssuerCandidates` puts the server-sent certificates first, so a self-signed look-alike carrying intOK's subject (sent before intOK, or instead of it) became "the issuer"; a staple whose CertID and responder key hash named the look-alike, signed by its key, then passed as the issuer's own answer and cleared the unknown revocation status.
- Fix: `FindIssuer` now takes a candidate only when its subject is the leaf's issuer name and its public key verifies the leaf's signature (`IssuedLeaf`), so a look-alike is passed over and the real issuer (from the server's chain or the built chain that `IssuerCandidates` appends) is the one the staple is judged against. The fix sits in the shared verifier, so the Schannel revocation path (`VerifyForSchannelRevocationCheck`, used by every TLS scheme through `ServerCertificateVerification`, including ftps, imaps, pop3s, smtps and ldaps, the HTTPS proxy and the anchor OCSP check) and `--cert-status` (`Verify`, from the hand-built TLS 1.2/1.3 handshakes and `HandBuiltCertificateVerifier`) are all covered. `ServerCertificateVerification.cs` needed no change.
- Unit test: `Security/Tls/Curl.Tls.UnitTests/FitnessStd325Tests.cs` (6 cases, platform-neutral, BCL `CertificateRequest` PKI). Against the unfixed verifier all four forged-staple cases returned Good and the genuine-staple-with-look-alike-first control was not Good; with the fix the forged ones are refused and the genuine one is Good.
- End-to-end, measured on Windows 2026-12-07 with an openssl-built PKI (root, intOK with CDP to a served empty root CRL, leaf with a dead CDP, self-signed look-alike, forged and genuine staples made with `openssl ocsp`), `openssl s_server -status_file` servers and a PowerShell TcpListener serving the CRL: `C:\Windows\System32\curl.exe` and the fixed Curl both exit 60 with `curl: (60) schannel: the revocation status is unknown` for the direct, `--cacert intOK` no-CDP leaf and `--proxy-cacert ... -x https://` repros; both exit 0 with the genuine intOK staple and 60 with no staple. The unfixed Curl exited 0 on the direct and no-CDP repros, so the harness reproduced the finding.
- Tests run (fast, one project at a time): Curl.Tls.UnitTests 1336 passed; Curl.Networking.UnitTests 5452 passed (33 skipped); Curl.Engine.UnitTests 3441 passed; Curl.Output.UnitTests 922 passed; Curl.Console.UnitTests 3691 passed. `dotnet build Curl.slnx -warnaserror` clean. CI runs the full fast suite on all three platforms.
- Not measured: the plain CONNECT proxy, HSTS upgrade and `--cert-status` variants end to end, and ftps/imaps/pop3s/smtps/ldaps end to end; they share the changed verifier. Coverage was not measured with Measure-CodeQuality.ps1; the new `IssuedLeaf` branches (name matches and key verifies, name matches and key does not) are both hit by the new tests.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: fdee708d b2a92c75 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. A forged OCSP staple from a look-alike issuer no longer clears an unknown revocation status; exit 60 as Windows curl, genuine staple still passes
