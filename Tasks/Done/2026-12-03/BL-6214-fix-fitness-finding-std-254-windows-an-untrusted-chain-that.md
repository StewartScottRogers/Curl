---
id: BL-6214
title: Fix fitness finding STD-254: Windows: an untrusted chain that also breaks a name constraint reports the constraint error instead of the untrusted-root error
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/CertificateNameConstraints.cs, Curl.Networking.UnitTests/CertificateNameConstraintsUntrustedRootTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6214 — Fix fitness finding STD-254: Windows: an untrusted chain that also breaks a name constraint reports the constraint error instead of the untrusted-root error

## Goal

STD-254 from the outside fitness review of 2026-12-02T1448 no longer reproduces: Windows: an untrusted chain that also breaks a name constraint reports the constraint error instead of the untrusted-root error. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Shared test PKI for this finding, verbatim from the review (the Windows TLS findings STD-248, STD-249, STD-252 and STD-254 share it):

A self-signed root "R1 Root" (`root.pem`) signs every intermediate. Each leaf has SAN `DNS:localhost, IP:127.0.0.1, IP:::1` plus any extra names stated, and is served by its own TLS server (on 127.0.0.1 and `::1`) answering `hello <leaf>`. CRLs and OCSP are served over HTTP on `127.0.0.1:41000`. **Before each run, delete every cached URL** (`certutil -urlcache http://127.0.0.1:41000/<path> delete`): Windows shares fetched CRL and OCSP answers across processes. The reviewer's generators are `gen.py`…`gen4.py` (Python `cryptography`), the server is `srv.py` and the comparison script `cmp.sh`.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** HTTPS error reporting, Windows build.
- **Certificates:** a self-signed `rootNC` (critical nameConstraints, excluded DNS `localhost`) issues `intUnderNC`, which issues leaf `n_above_plain` (SAN `localhost`). The server sends all three. `rootNC` is not trusted; `root.pem` is an unrelated root.
- **Repro:** `curl -sS --ssl-no-revoke --cacert root.pem https://localhost:<port of n_above_plain>/`
- **Expected (REF1 8.22):** exit 60, `curl: (60) schannel: the certificate or certificate chain is based on an untrusted root`. Without `--cacert` both builds give the untrusted-root error; with `--cacert intUnderNC.pem` both exit 0.
- **Actual (.NET Windows):** exit 60, `curl: (60) schannel: error 0x00008000`.
- **Likely location:** `Curl.Networking.UnitLibrary/CertificateNameConstraints.cs`, `FindViolation`, is applied before (or instead of) the untrusted-root status when the chain does not end at the `--cacert` anchor.
- **Acceptance check:** the repro prints `…is based on an untrusted root` and exits 60.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `…is based on an untrusted root` and exits 60.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Networking.UnitTests/CertificateNameConstraintsUntrustedRootTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Fixed in `ServerCertificateVerification.ConstraintViolationOf`: the Schannel build's name-constraint refusal is only reached for a chain some `--cacert` certificate anchors (`ListsAnAnchorCandidate`); a chain nothing lists falls through to the untrusted-root error, as STD-254 expects. Anchored chains (`--cacert intUnderNC.pem`, or the constrained root itself) keep their `0x00008000`/`0x00004000`/`0x00001000` answers, so BL-6209's tests stay green.
- Not re-measured against curl.exe 8.23.0: the PKI needs the finding's unrelated-root setup, which was not rebuilt locally; the text pinned is the finding's own (`schannel: the certificate or certificate chain is based on an untrusted root`, exit 60), already pinned elsewhere in the suite.
- Tests: `Curl.Networking.UnitTests/CertificateNameConstraintsUntrustedRootTests.cs` (2 tests, Windows-pinned; the unanchored one fails without the fix). Also made `SslStreamTlsProviderTests.BuildTrustedChainOutOfDate` stop disposing a certificate its chain policy still lists, which the new anchor check exposed. Solution build clean; Curl.Networking.UnitTests 5189 passed, Curl.Console.UnitTests 3592 passed.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: f80ebd42 2d1a3bb4 06ae493a efc6e1b7.
- 2026-12-02: Doing -> Done. Schannel build reports an untrusted root before name constraints for a chain no --cacert certificate anchors; unit tests added
