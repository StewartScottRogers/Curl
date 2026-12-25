---
id: BL-6918
title: OpenSSL build: a chain refusal outranks a host name mismatch since curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.NameChecks.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-19
---
# BL-6918 — OpenSSL build: a chain refusal outranks a host name mismatch since curl 8.24.0

## Goal

In the OpenSSL build, a server whose chain fails verification and whose certificate also does not match the host
is refused for the chain (`SSL certificate problem: <reason>`, its verify result), as curl 8.24.0 does, not for the name.

## Context

Found while doing BL-6880 (STD-471, ADR-1659). curl 8.24.0's OpenSSL build sets `SSL_VERIFY_PEER`, so OpenSSL refuses
a failing chain inside the handshake, before curl's own host name check (`ossl_verifyhost`) ever runs. Measured on
2026-12-18 with curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` (OpenSSL 4.1.1) against
`openssl s_server -verify 1` serving a leaf for `localhost` only:

- `curl -sS -o /dev/null --cacert other-ca.pem -w '%{ssl_verify_result}' https://127.0.0.1:P/` (unrelated CA and a
  name mismatch): `curl: (60) SSL certificate problem: unable to get local issuer certificate`, verify result 20,
  server log `tlsv1 alert unknown ca`.
- The same with an expired leaf and `--cacert root.pem`: `-v` shows `(OUT), TLS alert, certificate expired (557)`
  after `Certificate (11)`, then `SSL certificate problem: certificate has expired`, verify result 10.
- A name mismatch on a chain that verifies is unchanged: the handshake completes and the run ends
  `SSL: no alternative certificate subject name matches target IPv4 address '127.0.0.1'`.

Today `ServerCertificateVerification.Judge` checks the name first (ADR-1372, BL-5926, `RefusesTheName`,
`TlsFailureMessages.OpenSslPeerFailedVerification`), so the port names the mismatch, reports verify result 1 and,
the refusal being a name refusal, finishes the handshake before refusing. Start at `Judge` and
`WithTheNameCheckCurlRuns`; `VerifiesChainInHandshake` says when the new order applies (not under `-k`).

## Acceptance criteria

- [x] In the OpenSSL build without `-k`, a chain that fails verification together with a host name mismatch is
      refused with the chain's `SSL certificate problem: <reason>` text and its verify result, inside the handshake
      with the chain's alert, pinned by a unit test in `Curl.Networking.UnitTests`.
- [x] A name mismatch on a chain that verifies still finishes the handshake and keeps its `SSL: no alternative
      certificate subject name matches ...` text, and the Schannel build's order is unchanged.
- [x] `dotnet build -warnaserror` is clean, the fast tests are green and `Curl.Networking.UnitLibrary` stays inside
      the four quality gates.

## Notes

- 2026-12-19: Re-measured with curlimages/curl:8.24.0: untrusted chain + name mismatch -> exit 60 "SSL certificate problem: unable to get local issuer certificate", verify result 20. Fix in ServerCertificateVerification.NameChecks.cs (WithoutNameMismatchAFailingChainOutranks); ADR-1666. Updated 6 old-order test rows; new ServerCertificateVerificationTests.ChainOutranksName.cs. Networking.UnitTests 5915 passed; Measure-CodeQuality -Library Curl.Networking.UnitLibrary: 0 failing members.

## Log

- 2026-12-18: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: 3bf71fa5 144078ad 2c14afd7.
- 2026-12-19: Doing -> Done. OpenSSL build refuses a failing chain before a name mismatch (ADR-1666)
