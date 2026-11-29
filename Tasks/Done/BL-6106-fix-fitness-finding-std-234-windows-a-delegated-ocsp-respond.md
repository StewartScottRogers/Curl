---
id: BL-6106
title: Fix fitness finding STD-234: Windows: a delegated OCSP responder without id-pkix-ocsp-nocheck is trusted without any revocation check of the responder
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Tls.UnitLibrary/OcspStapleVerifier.cs, Curl.Tls.UnitLibrary/OcspCertificateFields.cs, Curl.Tls.UnitLibrary/CLAUDE.md, Curl.Tls.UnitTests/OcspStapleVerifierTests.cs, Curl.Tls.UnitTests/OcspTestPki.cs, Curl.Networking.UnitTests/ServerCertificateVerificationTests.AnchorOcsp.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6106 — Fix fitness finding STD-234: Windows: a delegated OCSP responder without id-pkix-ocsp-nocheck is trusted without any revocation check of the responder

## Goal

STD-234 from the outside fitness review of 2026-11-28 13:01 no longer reproduces: Windows: a delegated OCSP responder without id-pkix-ocsp-nocheck is trusted without any revocation check of the responder. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review `Curl-Fitness-Review-2026-11-28T1301` (commit `e3ec942`, the `preview` release binaries).

In the finding, .NET is this Curl, REF is curl 8.22.0 Schannel on Windows (Git for Windows `curl.exe`), REF2 is curl 8.18.0 OpenSSL on WSL Ubuntu. Measure real curl with `Record-CurlExchange.ps1` before pinning output text.

The reviewer used Python mocks and real servers in Docker (pinned images listed in the review workspace's TestServers.md); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Shared setup: A self-signed `root.pem` signs every intermediate: `intOC3.pem` (OCSP tests) and name-constraint CAs `ncExclRid.pem` (critical nameConstraints, excluded registeredID `1.2.3.4`) and `ncPermRid.pem` (permitted registeredID `1.2.3.4`). An HTTP server on `127.0.0.1:21383` serves CRLs and answers OCSP; each leaf has SAN `DNS:localhost, IP:127.0.0.1, IP:::1` unless stated and is served by its own TLS server answering `hello <leaf>`. **With `--cacert root.pem` (the Windows chain engine) the port matches curl in every case.** Before each run, delete every cached `127.0.0.1:2138x` URL (`certutil -urlcache <url> delete`): Windows shares fetched CRL and OCSP responses across processes. The reviewer's generator is `gen6.py`, the server `servers3.py` (`PREFIX=z_ HTTPPORT=21383`) and the comparison script `cmp.sh`.

The finding, verbatim:

- **Severity:** High · **Confidence:** Confirmed (direct 2 runs and the proxy form; re-verified by the orchestrator) · **Area:** HTTPS / HTTPS-proxy OCSP, Windows build, intermediate anchor. Next to the STD-215 fix.
- **Certificates:** delegated responders issued by `intOC3`, EKU `id-kp-OCSPSigning`, **no OCSPNoCheck**: `r6_rev_check` (CDP `http://127.0.0.1:21383/z/oc3resp.crl`, an intOC3 CRL that lists it), `r6_clean_check` (same CDP, not listed), `r6_nocdp_check` (no CDP). Leaves `z_rrevchk_good` and `z_rcleanchk_good`: no CDP; AIA OCSP `http://127.0.0.1:21383/ocsp/<leaf>`, answering "good", signed by `r6_rev_check` / `r6_clean_check` (responder certificate included). Controls: `z_rrevnc_good` (responder has OCSPNoCheck), `z_rnocdpchk_good`.
- **Repro:**
  - `curl -sS --cacert intOC3.pem https://localhost:<port of z_rrevchk_good>/`
  - `curl -sS --cacert intOC3.pem https://localhost:<port of z_rcleanchk_good>/`
  - `curl -sS -x https://localhost:<port of z_rrevchk_good> --proxy-cacert intOC3.pem http://target.invalid/`
- **Expected (REF 8.22.0 Schannel):** exit 60, `curl: (60) schannel: the revocation status is unknown`, for all three. The controls exit 0. With `--ssl-revoke-best-effort`, the "revoked" twins of these leaves exit 0.
- **Actual (.NET):** `hello z_rrevchk_good` / `hello z_rcleanchk_good`, exit 0, also through the proxy — an answer signed by a responder that its own CA has revoked is accepted. The "revoked" twins exit 60 "revoked" even with best-effort, where REF exits 0.
- **Likely location:** `Curl.Tls.UnitLibrary/OcspStapleVerifier.cs`, `IsAuthorised` / `IsDelegatedBy` (~lines 178–189): they check EKU, issuer, signature and validity, but not OCSPNoCheck (`1.3.6.1.5.5.7.48.1.5`) or the responder's own revocation status. Without OCSPNoCheck, check the responder certificate (or treat its answers as unverifiable, as Schannel does).
- **Acceptance check:** the `z_rrevchk_good` command exits 60 "the revocation status is unknown" (or "revoked"); `z_rrevnc_good` and `z_rnocdpchk_good` still exit 0.

## Acceptance criteria

- [x] the `z_rrevchk_good` command exits 60 "the revocation status is unknown" (or "revoked"); `z_rrevnc_good` and `z_rnocdpchk_good` still exit 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Reproduced rule: the Schannel revocation checks (`VerifyForSchannelRevocationCheck`) now report `ResponderNotAuthorised` for a delegated responder with a CRL distribution point and no `id-pkix-ocsp-nocheck`; its CRL is not fetched, since Schannel refuses a clean one too (ADR-1488). `--cert-status` (OpenSSL path) is unchanged.
- Verified end to end with a throwaway C# loopback mock (TLS leaves, OCSP and CRL over HTTP, `--cacert` an intermediate), Curl against Git curl 8.21.0 Schannel, identical on both: rrevchk_good 60 unknown, rcleanchk_good 60 unknown, rrevnc_good 0, rnocdpchk_good 0, revoked answer with `--ssl-revoke-best-effort` 0. The proxy form was not run; it takes the same verifier.
- `touches` widened to `OcspCertificateFields.cs`, the library CLAUDE.md and the tests; no task in Doing named them.
- Fast tests green (whole solution); `Measure-CodeQuality.ps1 -Library Curl.Tls.UnitLibrary`: 0 failing members.

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: cd57db82 69116afe 3d836d5e.
- 2026-11-28: Doing -> Done. A delegated OCSP responder with a CRL distribution point and no ocsp-nocheck no longer answers for a certificate on Windows, matching Schannel curl
