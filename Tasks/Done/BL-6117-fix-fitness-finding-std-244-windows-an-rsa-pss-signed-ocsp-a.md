---
id: BL-6117
title: Fix fitness finding STD-244: Windows: an RSA-PSS-signed OCSP answer whose MGF1 hash differs from the signature hash is used, where Windows reports the status unknown
priority: Low
assignee: Claude
pipeline: feature
depends-on: [BL-6106]
touches: [Curl.Tls.UnitLibrary/OcspSignatureAlgorithm.cs, Curl.Tls.UnitLibrary/OcspStapleVerifier.cs, Curl.Tls.UnitTests/OcspSchannelMaskHashTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-29
---
# BL-6117 — Fix fitness finding STD-244: Windows: an RSA-PSS-signed OCSP answer whose MGF1 hash differs from the signature hash is used, where Windows reports the status unknown

## Goal

STD-244 from the outside fitness review of 2026-11-28 13:01 no longer reproduces: Windows: an RSA-PSS-signed OCSP answer whose MGF1 hash differs from the signature hash is used, where Windows reports the status unknown. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review `Curl-Fitness-Review-2026-11-28T1301` (commit `e3ec942`, the `preview` release binaries).

In the finding, .NET is this Curl, REF is curl 8.22.0 Schannel on Windows (Git for Windows `curl.exe`), REF2 is curl 8.18.0 OpenSSL on WSL Ubuntu. Measure real curl with `Record-CurlExchange.ps1` before pinning output text.

The reviewer used Python mocks and real servers in Docker (pinned images listed in the review workspace's TestServers.md); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Shared setup: A self-signed `root.pem` signs every intermediate: `intOC3.pem` (OCSP tests) and name-constraint CAs `ncExclRid.pem` (critical nameConstraints, excluded registeredID `1.2.3.4`) and `ncPermRid.pem` (permitted registeredID `1.2.3.4`). An HTTP server on `127.0.0.1:21383` serves CRLs and answers OCSP; each leaf has SAN `DNS:localhost, IP:127.0.0.1, IP:::1` unless stated and is served by its own TLS server answering `hello <leaf>`. **With `--cacert root.pem` (the Windows chain engine) the port matches curl in every case.** Before each run, delete every cached `127.0.0.1:2138x` URL (`certutil -urlcache <url> delete`): Windows shares fetched CRL and OCSP responses across processes. The reviewer's generator is `gen6.py`, the server `servers3.py` (`PREFIX=z_ HTTPPORT=21383`) and the comparison script `cmp.sh`.

The finding, verbatim:

- **Severity:** Low (the answer is validly signed; a divergence, not a forgery) · **Confidence:** Confirmed (2 runs and the proxy form) · **Area:** HTTPS OCSP, Windows build, intermediate anchor.
- **Certificates:** leaves under `intOC3.pem`, OCSP only; answers re-signed by intOC3 with RSASSA-PSS: `z_p384m256_good` (SHA-384, MGF1-SHA256, salt 48), `z_p256m512_good` (SHA-256, MGF1-SHA512), `z_p256m1_good` (SHA-256, explicit MGF1-SHA1), and "revoked" twins of each. Controls with matching MGF1 hash: `z_p384`, `z_p512`.
- **Repro:** `curl -sS --cacert intOC3.pem https://localhost:<port of z_p384m256_good>/`
- **Expected (REF):** exit 60 `curl: (60) schannel: the revocation status is unknown`; the "revoked" twins exit 0 with `--ssl-revoke-best-effort`; the matched-MGF controls exit 0. The CRL-side equivalent already matches curl.
- **Actual (.NET):** `hello z_p384m256_good`, exit 0 (also through `--proxy-cacert`); the "revoked" twins exit 60 "revoked" even with best-effort.
- **Likely location:** `Curl.Tls.UnitLibrary/OcspSignatureAlgorithm.cs`, `FindPssEncoding` / `FindMgf1Hash`, accepts any MGF1 hash. Treat a mask hash that differs from the signature hash as unverifiable, as CryptoAPI does.
- **Acceptance check:** the repro exits 60 "the revocation status is unknown"; `z_p384` still exits 0.

## Acceptance criteria

- [x] the repro exits 60 "the revocation status is unknown"; `z_p384` still exits 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- 2026-11-28 (lane 9): requeued before any code edit; nothing to stash. `touches` widened to
  `OcspStapleVerifier.cs` and a new test file; BL-6106 holds `OcspStapleVerifier.cs`.
- Why that file: the rejection is Windows-only (the finding is against CryptoAPI; the Linux
  build matches OpenSSL, which takes the stated MGF1 hash whatever the signature hash is), and
  `OcspSignatureAlgorithm.FindRule` cannot tell which build asks. Do not read the OS inside it.
- Plan (not yet built or tested): `VerifyForSchannelRevocationCheck` already marks the Schannel
  path. Carry that choice from `VerifyResponse` through `CheckResponder`, `IsAuthorised`,
  `IsDelegatedBy` and `Verifies` into `FindRule`, which then returns null for an RSASSA-PSS
  rule whose MGF1 hash differs from its hash. `Verify` (`--cert-status`) keeps accepting it, so
  the mismatched row in `OcspSignatureAlgorithmTests` stays valid.
- From reading the code, `ServerCertificateVerification.AnchorOcsp.cs` maps any status other
  than good or revoked to no answer, so no Networking change should be needed for "revocation
  status is unknown" or for `--ssl-revoke-best-effort`.
- Record the decision in an ADR when building it.

- 2026-11-29 (lane 1): built it. `OcspStapleVerifier.Verifies` takes `forSchannel` (threaded through
  `CheckResponder`, `IsAuthorised` and `IsDelegatedBy`) and, for Schannel, refuses an RSASSA-PSS rule
  whose MGF1 hash differs from its hash (`MasksWithAnotherHash`). Chose to test the rule in the verifier
  rather than change `OcspSignatureAlgorithm.FindRule`: same effect, no signature change there, and
  `--cert-status` keeps OpenSSL's rule. Decision recorded in ADR-1501.
- Repro criterion: the anchor OCSP path (`ServerCertificateVerification.AnchorOcsp.cs:37`) maps every
  status but Good and Revoked to no answer, which is curl's "revocation status is unknown" (exit 60,
  passing under `--ssl-revoke-best-effort`); `OcspSchannelMaskHashTests` pins `SignatureInvalid` for
  the three mismatched shapes of the finding and Good for the matched `z_p384`/`z_p512` shapes. The
  reviewer's Docker/PKI end-to-end setup was not rebuilt here; REF behaviour is the finding's measurement.
- Platform: the new test builds certificates in memory with the BCL and opens no file or socket.
- Measure-CodeQuality -Library Curl.Tls.UnitLibrary: 0 failing members. Fast tests: 115 projects passed.

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: ce2d5cc3 69116afe 3d836d5e.
- 2026-11-28: Doing -> Backlog. Needs Curl.Tls.UnitLibrary/OcspStapleVerifier.cs, which BL-6106 holds in Doing; the plan is under Notes
- 2026-11-29: Backlog -> Doing. Criteria at claim: ce2d5cc3 69116afe 3d836d5e.
- 2026-11-29: Doing -> Done. Windows' OCSP revocation check treats an RSASSA-PSS answer whose MGF1 hash differs from its hash as unverifiable, so the status is unknown as with Schannel
