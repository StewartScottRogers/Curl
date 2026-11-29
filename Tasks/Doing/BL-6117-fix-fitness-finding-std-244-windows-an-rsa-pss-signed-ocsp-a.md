---
id: BL-6117
title: Fix fitness finding STD-244: Windows: an RSA-PSS-signed OCSP answer whose MGF1 hash differs from the signature hash is used, where Windows reports the status unknown
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Tls.UnitLibrary/OcspSignatureAlgorithm.cs]
requirement: none
created: 2026-11-28
completed:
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

- [ ] the repro exits 60 "the revocation status is unknown"; `z_p384` still exits 0.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [ ] `dotnet build` is clean and the fast tests pass.

## Notes

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: ce2d5cc3 69116afe 3d836d5e.
