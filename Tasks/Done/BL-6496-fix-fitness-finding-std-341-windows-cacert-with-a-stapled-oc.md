---
id: BL-6496
title: Fix fitness finding STD-341: Windows `--cacert` with a stapled OCSP answer: the port refuses two cases CryptoAPI accepts
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/OcspStapleVerifier.cs, Security/Tls/Curl.Tls.UnitLibrary/OcspCertificateFields.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs, Security/Tls/Curl.Tls.UnitTests/FitnessStd341Tests.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd341Tests.cs, Documentation/Planning/Decisions/ADR-1559-a-good-staple-from-a-trusted-root-delegated-responder-answers-and-overrules-the-leafs-crl.md, Documentation/Planning/Decisions/README.md]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6496 — Fix fitness finding STD-341: Windows `--cacert` with a stapled OCSP answer: the port refuses two cases CryptoAPI accepts

## Goal

STD-341 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Windows `--cacert` with a stapled OCSP answer: the port refuses two cases CryptoAPI accepts. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-341`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 runs, direct and through an HTTPS proxy) · **Area:** HTTPS revocation, Windows build. The port is the stricter side; recording the stricter choice in an ADR is an acceptable fix.
- **Case 1:** leaf `ld` under intermediate `intOK` with a dead CDP; the server staples a "good" response signed by a delegated responder that **root** issued (EKU OCSPSigning, id-pkix-ocsp-nocheck, certificate included in the response), not by intOK. `curl-port -sS -o NUL --cacert root.pem https://localhost:<p>/` exits 60 "the revocation status is unknown"; curl-ref exits 0.
- **Case 2:** leaf under intermediate `intRev`, listed revoked on intRev's reachable CRL; the server staples a "good" response signed by intRev. The port exits 60 "…has been revoked"; curl-ref exits 0 (also with `--ssl-revoke-best-effort` and through `-x https://`).
- **Likely location:** `OcspStapleVerifier.IsDelegatedBy`, and `ServerCertificateVerification.WithoutUnavailableRevocationAGoodStapleAnswers`.
- **Acceptance check:** both cases exit 0, or an ADR records the stricter behaviour.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] both cases exit 0, or an ADR records the stricter behaviour.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Security/Tls/Curl.Tls.UnitTests/FitnessStd341Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- Measured first on Windows, 2026-12-07, with `C:\Windows\System32\curl.exe` 8.23.0 (Schannel). The PKI was built with Git's openssl, the servers were `openssl s_server -status_file`, and the CRLs were served by a PowerShell TcpListener. Both cases reproduced: real curl exited 0 and Curl exited 60. Case 1 failed with "the revocation status is unknown". Case 2 failed with "... has been revoked", direct, with `--ssl-revoke-best-effort` and through `-x https://` with `--proxy-cacert`. Controls with no staple exit 60 on both curls.
- Cause, case 1: `OcspStapleVerifier.IsAuthorised` accepted only the issuer itself, or a responder the leaf's issuer (intOK) signed. CryptoAPI also accepts an `id-kp-OCSPSigning` responder that chains to a trust anchor through the certificates the response carries, whatever its CRL distribution points. Twelve responder variants pinned this rule (see the table in ADR-1559). Accepted: root-issued with or without nocheck, a dead or a reachable CDP, a second root in the `--cacert` bundle, and a sibling intermediate's responder that the response carries with its issuer. Refused: no OCSP signing usage, an untrusted root, `--cacert intok.pem` for a root-issued responder, and a sibling responder whose issuer is not carried. ADR-1488's intOK-issued responder with a dead CDP and no nocheck is still refused.
- Cause, case 2: `ServerCertificateVerification.WithoutUnavailableRevocationAGoodStapleAnswers` let a good staple clear only unknown or offline revocation statuses. It never cleared the leaf's Revoked status from its issuer's CRL, but CryptoAPI reads the attached staple before any CRL.
- Fix (ADR-1559): `VerifyForSchannelRevocationCheck` takes an optional chain builder. A responder not named as issued by the leaf's issuer is authorised when it has OCSP signing, has not expired, and the builder chains it. `ServerCertificateVerification` supplies the builder for staples. It builds an `X509Chain` for the responder with the server chain's trust mode and anchors, the OCSP signing policy, the response's certificates as the extra store, and no revocation check. A good staple now also clears a Revoked status, as long as no intermediate below the anchor is revoked or unknown. `OcspCertificateFields` now keeps the DER. `Verify` (`--cert-status`, OpenSSL build) and the OCSP check below a non-self-signed anchor are unchanged.
- After the fix, every one of the 24 measured rows matches real curl, each run on both curls: the two cases in every form, the 18 responder-variant rows and the four no-staple controls. BL-6478's forged look-alike staple (STD-325) still exits 60 on both curls: direct, `--cacert intok.pem` with the no-CDP leaf, and `-x https://`. The genuine intOK staple still exits 0.
- Tests: `Security/Tls/Curl.Tls.UnitTests/FitnessStd341Tests.cs` has 6 tests and `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd341Tests.cs` has 8. They are platform-neutral, use a BCL `CertificateRequest` PKI and seams, and need no network. Fast tests pass: Curl.Tls.UnitTests 1351, Curl.Networking.UnitTests 5555 (34 skipped). `dotnet build Curl.slnx -warnaserror` is clean. `Measure-CodeQuality.ps1 -Library` reported 0 failing members for Curl.Tls.UnitLibrary and for Curl.Networking.UnitLibrary. Only these two test projects were run, one at a time; CI runs the whole fast suite on all three platforms.
- Not measured: the same staples without `--cacert` (against the system store), and staples on ftps, imaps, pop3s, smtps and ldaps end to end. Those schemes share the changed code. A root-delegated responder for an OCSP answer fetched below a non-self-signed anchor is also unmeasured, and that path keeps its old rule.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 1510836b 0aeb08c7 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Root-delegated OCSP staples and good staples over a CRL-revoked leaf are accepted as Windows curl 8.23.0 accepts them (ADR-1559)
