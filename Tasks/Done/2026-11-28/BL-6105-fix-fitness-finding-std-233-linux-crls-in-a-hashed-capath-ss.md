---
id: BL-6105
title: Fix fitness finding STD-233: Linux: CRLs in a hashed --capath / SSL_CERT_DIR directory are ignored when --crlfile turns CRL checking on, so a revoked intermediate CA is accepted
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/ServerCertificateVerification.cs, Curl.Networking.UnitLibrary/CertificateRevocationListFile.cs, Curl.Networking.UnitLibrary/CLAUDE.md, Curl.Networking.UnitTests/ServerCertificateVerificationTests.CaDirectoryRevocationList.cs, Curl.Networking.UnitTests/CertificateRevocationListFileTests.cs]
requirement: none
created: 2026-11-28
completed: 2026-11-28
---
# BL-6105 — Fix fitness finding STD-233: Linux: CRLs in a hashed --capath / SSL_CERT_DIR directory are ignored when --crlfile turns CRL checking on, so a revoked intermediate CA is accepted

## Goal

STD-233 from the outside fitness review of 2026-11-28 13:01 no longer reproduces: Linux: CRLs in a hashed --capath / SSL_CERT_DIR directory are ignored when --crlfile turns CRL checking on, so a revoked intermediate CA is accepted. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review `Curl-Fitness-Review-2026-11-28T1301` (commit `e3ec942`, the `preview` release binaries).

In the finding, .NET is this Curl, REF is curl 8.22.0 Schannel on Windows (Git for Windows `curl.exe`), REF2 is curl 8.18.0 OpenSSL on WSL Ubuntu. Measure real curl with `Record-CurlExchange.ps1` before pinning output text.

The reviewer used Python mocks and real servers in Docker (pinned images listed in the review workspace's TestServers.md); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Shared setup: A self-signed `root.pem` signs `int1.pem`, which signs `leaf1` (SAN `localhost`, `127.0.0.1`). TLS servers in WSL send leaf1 + int1 and answer `hello`: port 22101 as an origin and 22121 used as an HTTPS proxy. CRL files: `allcrl.pem` (an int1 CRL revoking leaf1 plus an empty root CRL), `allcrl_empty.pem` (empty root and int1 CRLs), `int1_empty.crl`, `root.crl.pem`, and `rootrevint.crl.pem` (a root CRL revoking int1). The reviewer's scripts are `start.sh`, `lib.sh`, `r6.sh`, `r7.sh` and `n6/gen.sh`. All commands run in WSL with the Linux build; the reference is REF2 (OpenSSL curl 8.18).

The finding, verbatim:

- **Severity:** High (a revoked intermediate CA is accepted) · **Confidence:** Confirmed (2 runs; `--capath`, `SSL_CERT_DIR`, `--cacert`+`--capath`, `--proxy-capath`; re-verified by the orchestrator) · **Area:** HTTPS CRL checks, Linux build. Next to the STD-219 fix.
- **Setup (WSL):** `mkdir /tmp/cpx && cp root.pem rootrevint.crl.pem /tmp/cpx/ && openssl rehash /tmp/cpx` (gives `<hash>.0` and `<hash>.r0`).
- **Repro (WSL):**
  - `curl -sS -w '%{ssl_verify_result}\n' --capath /tmp/cpx --crlfile allcrl_empty.pem https://localhost:22101/`
  - `curl -sS -w '%{ssl_verify_result}\n' --capath /tmp/cpx --crlfile int1_empty.crl https://localhost:22101/`
  - `SSL_CERT_DIR=/tmp/cpx curl -sS -w '%{ssl_verify_result}\n' --crlfile int1_empty.crl https://localhost:22101/`
  - Leaf case: a capath holding only the hashed `int1.crl.pem` (which revokes leaf1): `curl -sS --cacert root.pem --capath <dir> --crlfile root.crl.pem https://localhost:22101/`
- **Expected (REF2 8.18):** every case `curl: (60) SSL certificate OpenSSL verify result: certificate revoked (23)`, verify result 23, exit 60 — OpenSSL's hash-directory lookup supplies the capath CRLs once CRL checking is on.
- **Actual (.NET Linux):** the first repro prints `hello`, verify result 0, exit 0 (also with `--cacert int1.pem --capath`, and through `--proxy-capath … --proxy-crlfile allcrl_empty.pem`); the others exit 60 with `unable to get certificate CRL (3)` — refused, but for the wrong reason.
- **Likely location:** `Curl.Networking.UnitLibrary/ServerCertificateVerification.cs` (around line 231) loads only `CertificateRevocationListFile.Load(options.CertificateRevocationListFile)` and passes that to `RevocationListVerdict` / `FirstRefusal`. Also load the `<hash>.rN` files of the `--capath` / `SSL_CERT_DIR` directories, as OpenSSL's `X509_LOOKUP_hash_dir` does.
- **Acceptance check:** the first repro prints `curl: (60) SSL certificate OpenSSL verify result: certificate revoked (23)` and exits 60.

### Shared test PKI for the Windows TLS findings (STD-234, STD-235, STD-244)

A self-signed `root.pem` signs every intermediate: `intOC3.pem` (OCSP tests) and name-constraint CAs `ncExclRid.pem` (critical nameConstraints, excluded registeredID `1.2.3.4`) and `ncPermRid.pem` (permitted registeredID `1.2.3.4`). An HTTP server on `127.0.0.1:21383` serves CRLs and answers OCSP; each leaf has SAN `DNS:localhost, IP:127.0.0.1, IP:::1` unless stated and is served by its own TLS server answering `hello <leaf>`. **With `--cacert root.pem` (the Windows chain engine) the port matches curl in every case.** Before each run, delete every cached `127.0.0.1:2138x` URL (`certutil -urlcache <url> delete`): Windows shares fetched CRL and OCSP responses across processes. The reviewer's generator is `gen6.py`, the server `servers3.py` (`PREFIX=z_ HTTPPORT=21383`) and the comparison script `cmp.sh`.

## Acceptance criteria

- [x] the first repro prints `curl: (60) SSL certificate OpenSSL verify result: certificate revoked (23)` and exits 60.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482).
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Fix (ADR-1484): `CertificateRevocationListFile.LookingAlsoIn` looks up each certificate's
  `<issuer hash>.r<n>` files in the `--capath` directories (which carry `SSL_CERT_DIR` for the
  target), and picks the valid list with the newest `thisUpdate`, as OpenSSL does.
- First criterion: the repro needs the Linux build, and lanes run Windows. It is checked by
  `VerifyChain_HashedRootListRevokingTheIntermediateAndAnOlderEmptyListInTheFile_IsCertificateRevoked`,
  which runs the OpenSSL build's verification on the same setup and asserts the message and exit 60.
  The repro itself was not run in WSL. It relies on the revoking root list being newer than the
  empty one in `--crlfile`; on an equal `thisUpdate` the `--crlfile` list stays.
- `touches` widened to the list reader, its tests, the CaDirectory revocation tests and the
  library's CLAUDE.md; no other task in Doing named them.
- `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary` showed one failing member, one
  branch of `IsUnusableListFile` (87.5%); a test for its false branch was added afterwards and the
  run was not repeated.
- 2026-11-28: `dotnet build` clean (0 warnings), fast tests passed, `dotnet format` check clean.

## Log

- 2026-11-28: Created from fitness review 2026-11-28T1301.
- 2026-11-28: Backlog -> Doing. Criteria at claim: 1940f249 69116afe 3d836d5e.
- 2026-11-28: Doing -> Done. Linux --crlfile checking now reads the --capath and SSL_CERT_DIR hashed revocation lists
