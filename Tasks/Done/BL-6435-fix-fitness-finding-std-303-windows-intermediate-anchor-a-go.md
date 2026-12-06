---
id: BL-6435
title: Fix fitness finding STD-303: Windows, intermediate anchor: a good stapled OCSP answer is ignored, so a valid server is refused with "revocation status is unknown"
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.AnchorRevocation.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd303Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6435 — Fix fitness finding STD-303: Windows, intermediate anchor: a good stapled OCSP answer is ignored, so a valid server is refused with "revocation status is unknown"

## Goal

STD-303 from the outside fitness review of 2026-12-05T1410 no longer reproduces: Windows, intermediate anchor: a good stapled OCSP answer is ignored, so a valid server is refused with "revocation status is unknown". Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-303`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (2 runs direct, 2 through a proxy) · **Area:** HTTPS and HTTPS-proxy revocation, Windows build
- **PKI:** `root.pem` issues `intOC3`, which issues the leaf `o_nothing` (SAN `localhost`, no CDP, no AIA). `st_good.der` is a "good" OCSP response for `o_nothing` signed by `intOC3`. `st_deleg.der` is the same answer signed by a delegated responder `r_nocheck` (issued by `intOC3`, EKU OCSPSigning, `id-pkix-ocsp-nocheck`, certificate included in the response).
- **Servers:** `openssl s_server -quiet -accept 127.0.0.1:20300 -cert o_nothing.pem -key o_nothing.key -cert_chain intOC3.pem -status_file st_good.der -www`; the same on 20305 with `-status_file st_deleg.der`.
- **Repro:**
  - `curl-port -sS -o NUL --cacert intOC3.pem https://localhost:20300/` (also 20305, and also with `--cert-status`)
  - `curl-port -sS -o NUL -x https://localhost:20300 --proxy-cacert intOC3.pem http://target.invalid/`
- **Expected (System32 curl 8.23.0):** exit 0. A revoked staple gives exit 60 "…has been revoked" and no staple gives exit 60 "the revocation status is unknown"; the port already matches those two.
- **Actual:** `curl: (60) schannel: the revocation status is unknown`, exit 60, direct and through the proxy.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.AnchorRevocation.cs`, `WorkOutBelowAnchorRevocation` / `RevocationOf`, which fetch only AIA OCSP and CRLs and never consult the status `StapledRevocationStatus` computed. A Good staple should count as `BelowAnchorRevocation.Clean` for the leaf element.
- **Acceptance check:** both repro commands exit 0; a server stapling a revoked answer for the same leaf still exits 60 with "…has been revoked".

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] both repro commands exit 0; a server stapling a revoked answer for the same leaf still exits 60 with "…has been revoked".
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd303Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- Cause: below a non-self-signed `--cacert`/`--proxy-cacert` anchor the Windows engine reports every
  revocation status unknown, so `ServerCertificateVerification.WorkOutBelowAnchorRevocation` asks each
  certificate below the anchor online (AIA OCSP, then CRLs). It never consulted the staple
  `StapledRevocationStatus` had already verified, so a leaf with no AIA and no CDP stayed `Unresolved`
  and failed "the revocation status is unknown" even with a good staple. Fix: `Judge` now remembers
  each chain's staple (`RememberStapleOf`, which also drops a cached answer for that chain), and a good
  staple makes the leaf (chain element 0 only) `Clean`; every intermediate below the anchor is still
  asked online, so BL-6432's rule (a staple answers only for the leaf) holds. A revoked or unusable
  staple leaves the online check as before (a revoked one is refused by `RevokedStapleRefusal`).
- Measured (2026-12-05, Windows): a throwaway bash/openssl script (not committed, no Python) built the
  finding's PKI with Git's OpenSSL 3.5.9 (root -> intOC3 -> o_nothing, SAN localhost, no CDP/AIA;
  `st_good.der` signed by intOC3, `st_deleg.der` by a delegated responder with OCSPSigning and
  ocsp-nocheck carried in the response, `st_rev.der` revoked) and served each with
  `openssl s_server -cert_chain intOC3.pem -status_file ...`, plus one with no staple.
  `C:\Windows\System32\curl.exe` 8.23.0, `--cacert intOC3.pem`, with and without `--cert-status`, and
  `-x https://localhost:<port> --proxy-cacert intOC3.pem http://target.invalid/`: good and delegated
  staple exit 0; revoked exit 60 "...has been revoked"; no staple exit 60 "the revocation status is
  unknown". Curl before the fix: exit 60 "unknown" for the six good/delegated cases; after the fix all
  twelve cases match curl's first stderr line and exit code. Also measured: a deeper chain
  intOC3 -> int2 (no CDP/AIA) -> leaf with a good staple signed by int2 is exit 60 "unknown" in both
  (exit 0 with `--ssl-revoke-best-effort` in both), and `--cacert root.pem` (STD-300's root-anchor
  case) is exit 60 "unknown" in both, good staple or not.
- Not measured: Linux and macOS (the OpenSSL build never lets a staple answer revocation;
  `StapledRevocationStatus` is null there, so this path does not change).
- Unit tests: `FitnessStd303Tests` drives `Judge` with a real root -> intOC3 -> [int2 ->] leaf PKI and
  the engine's under-anchor statuses through the seams (Schannel build's logic, which runs on every
  OS, so platform-neutral), with the OCSP and CRL fetch seams failing the test if asked.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: f98988e4 a1f7882f 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. A good staple now settles the leaf below a non-self-signed anchor; intermediates still asked online; all 12 repro cases match curl 8.23.0 (measured)
