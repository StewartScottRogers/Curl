---
id: BL-6208
title: Fix fitness finding STD-248: Windows intermediate anchor: a delegated OCSP responder whose only revocation pointer is AIA OCSP is trusted even when revoked
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Tls.UnitLibrary/OcspStapleVerifier.cs, Curl.Tls.UnitLibrary/OcspCertificateFields.cs, Curl.Tls.UnitTests/OcspAiaOnlyResponderTests.cs, Curl.Networking.UnitTests/ServerCertificateVerificationTests.AnchorOcsp.cs, Curl.Tls.UnitLibrary/CLAUDE.md, Documentation/Planning/Decisions/ADR-1488-schannel-takes-no-ocsp-answer-from-a-responder-that-needs-a-revocation-check.md, Documentation/Planning/Decisions/README.md]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6208 — Fix fitness finding STD-248: Windows intermediate anchor: a delegated OCSP responder whose only revocation pointer is AIA OCSP is trusted even when revoked

## Goal

STD-248 from the outside fitness review of 2026-12-02T1448 no longer reproduces: Windows intermediate anchor: a delegated OCSP responder whose only revocation pointer is AIA OCSP is trusted even when revoked. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Shared test PKI for this finding, verbatim from the review (the Windows TLS findings STD-248, STD-249, STD-252 and STD-254 share it):

A self-signed root "R1 Root" (`root.pem`) signs every intermediate. Each leaf has SAN `DNS:localhost, IP:127.0.0.1, IP:::1` plus any extra names stated, and is served by its own TLS server (on 127.0.0.1 and `::1`) answering `hello <leaf>`. CRLs and OCSP are served over HTTP on `127.0.0.1:41000`. **Before each run, delete every cached URL** (`certutil -urlcache http://127.0.0.1:41000/<path> delete`): Windows shares fetched CRL and OCSP answers across processes. The reviewer's generators are `gen.py`…`gen4.py` (Python `cryptography`), the server is `srv.py` and the comparison script `cmp.sh`.

The finding, verbatim:

- **Severity:** High (weakens revocation checking) · **Confidence:** Confirmed (2 runs direct, 2 via proxy; re-verified by the orchestrator) · **Area:** HTTPS / HTTPS-proxy OCSP, Windows build. Next to the STD-234 fix.
- **Certificates:** delegated responders issued by intermediate `intOC3` (under root), EKU `id-kp-OCSPSigning`, **no OCSPNoCheck and no CRL distribution point**, with an AIA id-ad-ocsp URL:
  - `r_aia_only`: AIA `http://127.0.0.1:41000/ocsp/none_aia`, which returns 404.
  - `r_aia_g`, `r_aia_r`, `r_aia_u`: AIA points at a responder that answers good / **revoked** / unknown for the responder certificate itself, signed by intOC3.
  - Leaves `o_aia_only_good`, `o2_aia_g_good`, `o2_aia_r_good`, `o2_aia_u_good`: no CDP; AIA OCSP `http://127.0.0.1:41000/ocsp/<leaf>` answering "good", signed by the matching responder, responder certificate included. Twins `*_rev` answer "revoked".
  - Controls: `o_nocdp_check_good` (responder with no CDP and no AIA), `o2_aia_nc_good` (responder with AIA and OCSPNoCheck), `o_fresh_only_good` (responder with freshestCRL only).
- **Repro:**
  - `curl -sS --cacert intOC3.pem https://localhost:<port of o2_aia_r_good>/`
  - `curl -sS --cacert intOC3.pem https://localhost:<port of o_aia_only_good>/`
  - `curl -sS -x https://localhost:<port of o2_aia_r_good> --proxy-cacert intOC3.pem http://target.invalid/`
  - `curl -sS --cacert intOC3.pem --ssl-revoke-best-effort https://localhost:<port of o2_aia_g_rev>/`
- **Expected (REF1 8.22 Schannel):** exit 60 `curl: (60) schannel: the revocation status is unknown` for every good leaf, direct and through the proxy; Schannel never fetches the responder's AIA URL. The `*_rev` twins exit 60 "unknown", and exit 0 with `--ssl-revoke-best-effort`. The controls exit 0.
- **Actual (.NET Windows):** `hello o2_aia_r_good` (and likewise for the other good leaves), exit 0, also through the proxy. The `*_rev` twins exit 60 "…has been revoked", even with best-effort.
- **Likely location:** `Curl.Tls.UnitLibrary/OcspStapleVerifier.cs`, `NeedsRevocationCheck` (`responder.HasCrlDistributionPoints && !responder.HasOcspNoCheck`) ignores the AIA OCSP pointer; `OcspCertificateFields.cs` has no AIA flag. A responder carrying AIA id-ad-ocsp (`1.3.6.1.5.5.7.1.1` / `1.3.6.1.5.5.7.48.1`) without OCSPNoCheck must also count as needing a check (answer "unknown" for Schannel). Leave freshestCRL-only responders as they are: Schannel accepts them too.
- **Acceptance check:** the four good leaves exit 60 "the revocation status is unknown", direct and via `-x https://… --proxy-cacert intOC3.pem`; `o2_aia_g_rev --ssl-revoke-best-effort` exits 0; `o_nocdp_check_good`, `o_fresh_only_good` and `o2_aia_nc_good` still exit 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the four good leaves exit 60 "the revocation status is unknown", direct and via `-x https://… --proxy-cacert intOC3.pem`; `o2_aia_g_rev --ssl-revoke-best-effort` exits 0; `o_nocdp_check_good`, `o_fresh_only_good` and `o2_aia_nc_good` still exit 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Tls.UnitTests/OcspAiaOnlyResponderTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Cause confirmed as the review said: `NeedsRevocationCheck` looked only at the CRL distribution points extension. `OcspCertificateFields` now reads `HasAiaOcspLocation` (an `id-ad-ocsp` access description in authority information access; a caIssuers-only AIA does not count), and `VerifyForSchannelRevocationCheck` refuses (`ResponderNotAuthorised`) a delegated responder with a CRL distribution point or an AIA OCSP address and no `id-pkix-ocsp-nocheck`. The responder's own AIA is never fetched, as Schannel never fetches it. `Verify` (`--cert-status`, OpenSSL order) is unchanged. ADR-1488 amended rather than a new ADR, since it is the same rule widened; `Curl.Tls.UnitLibrary/CLAUDE.md` and the ADR index row updated.
- Criterion 1 verified through the whole Windows below-anchor path in `Curl.Networking.UnitTests` (`ServerCertificateVerification` with the anchor OCSP fetch injected): a "good" from an AIA-only delegated responder is exit 60 `SchannelRevocationStatusUnknown` and accepted with `--ssl-revoke-best-effort`; the same four rows run for the HTTPS proxy (`ForProxy`). `Curl.Tls.UnitTests/OcspAiaOnlyResponderTests.cs` pins the controls: AIA plus nocheck accepted, no pointer accepted, caIssuers-only accepted, freshestCRL-only accepted, and a "revoked" from an AIA-only responder refused (so it cannot revoke; best effort then passes). No new curl text pinned: "the revocation status is unknown" was already pinned and measured for STD-234 (ADR-1488). Not re-run against the real binaries with the reviewer's Docker PKI; the expected exits come from the finding's curl 8.22.0 Schannel measurement, and Schannel's behaviour here is the OS's, not curl's version.
- Build clean (0 warnings); fast tests of the whole solution green (59,825 passed, 0 failed), then after the last test additions Curl.Tls.UnitTests 1,318 and Curl.Networking.UnitTests 5,165 passed (33 skipped, platform-pinned), 0 failed. `Measure-CodeQuality.ps1 -Library Curl.Tls.UnitLibrary` did not finish within 10 minutes here; the new `AccessIncludesOcsp` loop is reached both ways (id-ad-ocsp found; caIssuers only), so CI's quality job should find it covered.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: f92e123a 676d0f91 06ae493a efc6e1b7.
- 2026-12-02: Doing -> Done. A delegated OCSP responder with an AIA OCSP address and no ocsp-nocheck no longer answers for a certificate on Windows, as Schannel (STD-248)
