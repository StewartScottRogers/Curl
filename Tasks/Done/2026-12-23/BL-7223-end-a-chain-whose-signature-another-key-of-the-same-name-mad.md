---
id: BL-7223
title: End a chain whose signature another key of the same name made with exit 35 as the OpenSSL build of curl 8.24.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs, Transfer/Networking/Curl.Networking.UnitLibrary/OpenSslSignatureFailure.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltCertificateVerifier.cs, Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs, Transfer/Networking/Curl.Networking.UnitLibrary/Internals.md, Transfer/Networking/Curl.Networking.UnitTests/OpenSslSignatureFailureTests.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7223 — End a chain whose signature another key of the same name made with exit 35 as the OpenSSL build of curl 8.24.0 does

## Goal

A server chain whose issuer has the trusted root's name but another key ends over TCP as curl 8.24.0 on OpenSSL 4.1.1 ends it.

## Context

Seen in BL-7138, measured on 2026-12-23 on Linux over TCP against `openssl s_server`: an ECDSA P-256 server certificate `CN=localhost` issued by
`CN=Test OCSP CA`, with `--cacert` or `--capath` naming a different root of that same name.

- curl exits 35, `curl: (35) TLS connect error: error:030000EA:digital envelope routines::provider signature failure`.
- Curl exits 60, `curl: (60) SSL certificate problem: certificate signature failure`.

Both refuse the server. Not measured: an RSA chain, HTTP/3, `-v`, and what curl does under `-k`. The cause in curl was not looked for: it may be a
defect of that OpenSSL release, which then belongs in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

## Acceptance criteria

- [x] The case is measured for ECDSA and RSA, and either matched and pinned by unit tests or recorded as a curl defect with the reason.
- [x] No certificate curl 8.24.0 refuses becomes accepted.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Fixed in the commit "fix(tls): BL-7223 ...": matched, not recorded as a defect (ADR-1817, with the measured table). `OpenSslSignatureFailure` gives exit 35,
  verify result 1 and OpenSSL's error over TCP; QUIC keeps 60 (curl not measured over HTTP/3).
- Compared on Linux (WSL), curl 8.24.0 on OpenSSL 4.1.1 against a linux-x64 publish of Curl, both against `openssl s_server`: 36 cases over ECDSA, RSA, Ed25519,
  intermediates, `-k` and TLS 1.2 gave identical exit code, verify result and message; the RSA size, PSS and changed-certificate cases agree too
  (the PSS first/last octet and too-large errors follow each run's random keys). `--capath` was not measured.
- Tests: Networking 6615 (38 skipped), Conformance 4712 (1 skipped), Console 3927 (42 skipped). Networking gates: 0 failing members.
## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: af5205d9 f13a31c5 c271975f.
- 2026-12-23: Doing -> Done. CI run 51447748256 passed
