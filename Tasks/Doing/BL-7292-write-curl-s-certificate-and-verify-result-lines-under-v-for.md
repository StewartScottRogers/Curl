---
id: BL-7292
title: Write curl's certificate and verify-result lines under -v for a resumed TLS session
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7292 — Write curl's certificate and verify-result lines under -v for a resumed TLS session

## Goal

Under `-v` a resumed connection prints the lines curl 8.24.0 prints for it.

## Context

Measured on 2026-12-23 in BL-7247, Linux containers, nginx 1.31.11 with tickets on, curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`), `-H "Connection: close"`.
`curl -v --cacert root.pem URL URL`, second connection, TLS 1.3 resumed by both. curl prints and Curl does not: `* SSL verify result: 0` after `SSL reusing session`; `* ALPN: deferred handshake for early data using 'http/1.1'.` with `--tls-earlydata`; and after the ALPN line the whole `* Server certificate:` block, `* OpenSSL verify result: 0` and `* SSL certificate verified via OpenSSL.`, taken from the certificate the session holds. With early data curl writes `ALPN: server confirmed to use 'http/1.1'` where Curl writes `ALPN: server accepted http/1.1`, and `SSL sending N bytes of early data` after the ClientHello rather than before it. `%{num_certs}` 0, empty `%{certs}` and `%{ssl_verify_result}` 0 already match.
Before BL-7247 only an `--ssl-sessions` run showed this; now any second connection of a run does. `TlsSessionRecord.PeerCertificate` holds the certificate. The verify result under `-k` (20 for an unknown issuer) is not held in the record; what curl prints for it on a resumed connection is not measured.

## Acceptance criteria

- [ ] `curl -v` over a resumed connection prints the same lines as curl 8.24.0, with and without `--tls-earlydata`, and under `-k`.
- [ ] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Measured by session lane 1 on 2026-12-24 with curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`, OpenSSL 4.1.1) against nginx 1.31.11 on Linux, 22 cases; no code was
changed and Curl was not run. The recorded output, the case script and the nginx configuration are in `lane1-work/bl7292` of the session's scratch folder on that computer.

- `SSL reusing session` and then `SSL verify result: N` come before `ALPN: curl offers`. N is hexadecimal: `14` under `-k` for an unknown issuer (code 20). `%{ssl_verify_result}` is 20 there.
- A resumed connection's certificate block has no `Certificate level` lines, but has the `subjectAltName` line (not under `-k`) and a pin's `public key hash`. The verify result under `-k` is `14`,
  followed by ` SSL certificate verification failed, continuing anyway!`.
- With early data the order is `SSL session allows`, `ALPN: deferred handshake for early data using`, `Established connection`, ClientHello, change cipher spec, `SSL sending N bytes of early data`,
  the trust lines, then the server's messages; `ALPN: server confirmed to use` stands where `server accepted` does otherwise.
- When a session is offered and the server does not resume it, curl writes `SSL session not resumed by server, doing full checks` after the ALPN line and before `Server certificate:`,
  over TLS 1.2 and 1.3, with `-k` and with early data.
- A resumed TLS 1.2 connection gave `%{num_certs}` 0 or 1 only as the server resumed it or not. HTTPS proxies were not measured.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 71d502ee 47f88e4b c271975f.
- 2026-12-24: Doing -> Backlog. Session lane 6 takes it with BL-7303 and BL-7319, which change the same lines; nothing was changed in the code
- 2026-12-24: Backlog -> Doing. Criteria at claim: 71d502ee 47f88e4b c271975f.
